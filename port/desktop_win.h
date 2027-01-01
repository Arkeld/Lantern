// Win32 presentation layer. The Blood event loop owns the catalog and filter state.
#define UNICODE
#define _UNICODE
#define COBJMACROS
#ifndef _WIN32_WINNT
#define _WIN32_WINNT 0x0A00
#endif
#include <windows.h>
#include <windowsx.h>
#include <shlobj.h>
#include <shlwapi.h>
#include <commctrl.h>
#include <mfapi.h>
#include <mfplay.h>
#include <stdlib.h>
#include <wchar.h>
#include <stdio.h>
#include <string.h>

enum { OPEN=100, PARENT, REFRESH, PATHBOX, QUERY, MODE, KIND, ORDER, DEEP, MANUAL, DIRS, STATUS, GRID };
static HWND win,ctl[GRID+1],preview;
static HFONT font;
static HBRUSH bg;
static IMFPMediaPlayer *player;
static wchar_t **paths,**dirs,request[32768],root[32768];
static int count,capacity,ndirs,offset,columns=1,pending,down=-1;
static POINT origin;
static HANDLE watcher=INVALID_HANDLE_VALUE;
static BOOL quitting;
static HBITMAP large;
static int selected;
static int volume=80;
typedef struct { int key; HBITMAP bmp; } Tile;
static Tile cache[192];

static void dispose_tiles(void){
    for(int i=0;i<192;i++){if(cache[i].bmp) DeleteObject(cache[i].bmp);cache[i]=(Tile){-1,NULL};}
}
void lantern_reset(void){
    dispose_tiles();
    for(int i=0;i<count;i++)free(paths[i]);
    count=offset=0;down=-1;
}
static void clear_dirs(void){
    SendMessage(ctl[DIRS],LB_RESETCONTENT,0,0);
    for(int i=0;i<ndirs;i++)free(dirs[i]);
    free(dirs);dirs=NULL;ndirs=0;
}
static wchar_t *wide(const uint8_t *s,size_t len){
    if(len>INT_MAX)return NULL;
    int n=MultiByteToWideChar(CP_UTF8,MB_ERR_INVALID_CHARS,(LPCSTR)s,(int)len,NULL,0);
    wchar_t *w=calloc((size_t)n+1,sizeof(wchar_t));
    if(w&&n)MultiByteToWideChar(CP_UTF8,0,(LPCSTR)s,(int)len,w,n);
    return w;
}
static void watch_folder(void){
    if(watcher!=INVALID_HANDLE_VALUE)FindCloseChangeNotification(watcher);
    watcher=INVALID_HANDLE_VALUE;
    if(!Button_GetCheck(ctl[MANUAL])&&*root)
        watcher=FindFirstChangeNotification(root,Button_GetCheck(ctl[DEEP]),FILE_NOTIFY_CHANGE_FILE_NAME|FILE_NOTIFY_CHANGE_DIR_NAME|FILE_NOTIFY_CHANGE_LAST_WRITE);
}
void lantern_put(uint64_t slot,const uint8_t *s,size_t len){
    wchar_t *w=wide(s,len);if(!w)return;
    if(slot==1){lstrcpyn(root,w,32768);SetWindowText(ctl[PATHBOX],w);watch_folder();}
    if(slot==2){SetWindowText(ctl[STATUS],w);UpdateWindow(ctl[STATUS]);}
    if(slot==3)clear_dirs();
    if(slot==4){
        wchar_t **more=realloc(dirs,(ndirs+1)*sizeof(*dirs));
        if(more){dirs=more;dirs[ndirs++]=w;SendMessage(ctl[DIRS],LB_ADDSTRING,0,(LPARAM)PathFindFileName(w));return;}
    }
    if(slot==5){
        if(count==capacity){
            int n=capacity?capacity*2:512;
            wchar_t **more=realloc(paths,n*sizeof(*paths));
            if(!more){free(w);return;}paths=more;capacity=n;
        }
        paths[count++]=w;return;
    }
    free(w);
}
static HBITMAP thumb(LPCWSTR path,int w,int h){
    IShellItemImageFactory *f=NULL;HBITMAP image=NULL;
    if(SUCCEEDED(SHCreateItemFromParsingName(path,NULL,&IID_IShellItemImageFactory,(void**)&f))){
        SIZE sz={w,h};IShellItemImageFactory_GetImage(f,sz,SIIGBF_BIGGERSIZEOK,&image);
        IShellItemImageFactory_Release(f);
    }
    return image;
}
static void fit(HDC dc,HBITMAP image,RECT area){
    BITMAP bm;if(!image||!GetObject(image,sizeof(bm),&bm)||bm.bmWidth<1||bm.bmHeight<1)return;
    int w=area.right-area.left,h=area.bottom-area.top;
    double scale=min((double)w/bm.bmWidth,(double)h/bm.bmHeight);
    int x=(int)(scale*bm.bmWidth),y=(int)(scale*bm.bmHeight);
    HDC src=CreateCompatibleDC(dc);HGDIOBJ old=SelectObject(src,image);
    SetStretchBltMode(dc,HALFTONE);SetBrushOrgEx(dc,0,0,NULL);
    StretchBlt(dc,area.left+(w-x)/2,area.top+(h-y)/2,x,y,src,0,0,bm.bmWidth,bm.bmHeight,SRCCOPY);
    SelectObject(src,old);DeleteDC(src);
}
static void external(int i){
    if(i>=0&&i<count)ShellExecute(win,L"open",paths[i],NULL,NULL,SW_SHOWNORMAL);
}
static void reveal(int i){
    if(i<0||i>=count)return;
    PIDLIST_ABSOLUTE pid=ILCreateFromPath(paths[i]);
    if(pid){SHOpenFolderAndSelectItems(pid,0,NULL,0);CoTaskMemFree(pid);}
}
static void drag(int i){
    IShellItem *file=NULL;IDataObject *obj=NULL;DWORD effect;
    if(SUCCEEDED(SHCreateItemFromParsingName(paths[i],NULL,&IID_IShellItem,(void**)&file))){
        if(SUCCEEDED(IShellItem_BindToHandler(file,NULL,&BHID_DataObject,&IID_IDataObject,(void**)&obj))){
            SHDoDragDrop(win,obj,NULL,DROPEFFECT_COPY,&effect);IDataObject_Release(obj);
        }
        IShellItem_Release(file);
    }
}
static void close_media(void){
    if(player){IMFPMediaPlayer_Shutdown(player);IMFPMediaPlayer_Release(player);player=NULL;}
    if(large){DeleteObject(large);large=NULL;}
}
static void display(HWND h,int i){
    if(i<0||i>=count)return;
    close_media();selected=i;SetWindowText(h,paths[i]);
    LPCWSTR ext=PathFindExtension(paths[i]);
    if(PathMatchSpec(ext,L".png;.jpg;.jpeg;.gif;.tif;.tiff;.bmp;.webp;.avif;.heic")){
        large=thumb(paths[i],2048,2048);
    }else{
        wchar_t url[32768];DWORD n=32768;
        HRESULT hr=UrlCreateFromPath(paths[i],url,&n,0);
        if(SUCCEEDED(hr))hr=MFPCreateMediaPlayer(url,FALSE,0,NULL,h,&player);
        if(SUCCEEDED(hr)&&player){
            IMFPMediaPlayer_SetVolume(player,volume/100.f);
            hr=IMFPMediaPlayer_Play(player);
        }
        if(FAILED(hr)){
            wchar_t msg[256];swprintf(msg,256,L"Windows playback failed (0x%08lX). Open in the default player?",(unsigned long)hr);
            close_media();if(MessageBox(h,msg,L"Lantern",MB_YESNO)==IDYES)external(i);
        }
    }
    InvalidateRect(h,NULL,TRUE);
}
static LRESULT CALLBACK view_proc(HWND h,UINT m,WPARAM w,LPARAM l){
    if(m==WM_DESTROY){close_media();preview=NULL;EnableWindow(win,TRUE);SetForegroundWindow(win);return 0;}
    if(m==WM_KEYDOWN){
        if(w==VK_ESCAPE)DestroyWindow(h);
        if(w==VK_LEFT||w==VK_RIGHT)display(h,selected+(w==VK_LEFT?-1:1));
        if(w=='O')external(selected);
        if(w=='F')reveal(selected);
        if(player&&w==VK_SPACE){
            MFP_MEDIAPLAYER_STATE state;
            if(SUCCEEDED(IMFPMediaPlayer_GetState(player,&state))){
                if(state==MFP_MEDIAPLAYER_STATE_PLAYING)IMFPMediaPlayer_Pause(player);
                else IMFPMediaPlayer_Play(player);
            }
        }
        if(player&&(w==VK_UP||w==VK_DOWN)){
            volume=max(0,min(100,volume+(w==VK_UP?5:-5)));
            IMFPMediaPlayer_SetVolume(player,volume/100.f);
        }
        return 0;
    }
    if(m==WM_PAINT){
        PAINTSTRUCT ps;HDC dc=BeginPaint(h,&ps);RECT r;GetClientRect(h,&r);
        if(large)fit(dc,large,r);
        else if(player)IMFPMediaPlayer_UpdateVideo(player);
        EndPaint(h,&ps);return 0;
    }
    if(m==WM_SIZE&&player)IMFPMediaPlayer_UpdateVideo(player);
    return DefWindowProc(h,m,w,l);
}
static void scroll_to(HWND h,int y){
    RECT r;GetClientRect(h,&r);
    columns=max(1,r.right/198);
    int end=((count+columns-1)/columns)*176;
    offset=max(0,min(y,end-r.bottom));
    SCROLLINFO si={sizeof(si),SIF_RANGE|SIF_PAGE|SIF_POS,0,max(0,end-1),(UINT)r.bottom,offset,0};
    SetScrollInfo(h,SB_VERT,&si,TRUE);InvalidateRect(h,NULL,TRUE);
}
static LRESULT CALLBACK grid_proc(HWND h,UINT m,WPARAM w,LPARAM l){
    RECT r;GetClientRect(h,&r);int cell=max(1,r.right/columns);
    int x=GET_X_LPARAM(l),y=GET_Y_LPARAM(l);
    int i=((y+offset)/176)*columns+x/cell;
    if(m==WM_SIZE){scroll_to(h,offset);return 0;}
    if(m==WM_VSCROLL){
        SCROLLINFO si={sizeof(si),SIF_TRACKPOS};GetScrollInfo(h,SB_VERT,&si);
        int cmd=LOWORD(w);
        if(cmd!=SB_ENDSCROLL)scroll_to(h,cmd==SB_THUMBTRACK||cmd==SB_THUMBPOSITION?si.nTrackPos:
            offset+(cmd==SB_LINEUP?-64:cmd==SB_LINEDOWN?64:cmd==SB_PAGEUP?-r.bottom:r.bottom));
        return 0;
    }
    if(m==WM_MOUSEWHEEL){scroll_to(h,offset-GET_WHEEL_DELTA_WPARAM(w));return 0;}
    if(m==WM_RBUTTONUP){reveal(i);return 0;}
    if(m==WM_LBUTTONDOWN&&i<count){SetFocus(h);origin=(POINT){x,y};down=i;SetCapture(h);return 0;}
    if(m==WM_MOUSEMOVE&&down>=0&&(abs(origin.x-x)>5||abs(origin.y-y)>5)){
        int file=down;down=-1;ReleaseCapture();if(file<count)drag(file);return 0;
    }
    if(m==WM_CAPTURECHANGED)down=-1;
    if(m==WM_LBUTTONUP){
        int file=down;down=-1;ReleaseCapture();
        if(file==i&&file>=0&&file<count&&!preview){
            preview=CreateWindow(L"LanternView",L"Viewer",WS_OVERLAPPEDWINDOW|WS_VISIBLE,100,80,1080,780,win,NULL,GetModuleHandle(NULL),NULL);
            if(preview){EnableWindow(win,FALSE);display(preview,i);SetFocus(preview);}
        }
        return 0;
    }
    if(m==WM_PAINT){
        PAINTSTRUCT ps;HDC dc=BeginPaint(h,&ps);
        SetBkMode(dc,TRANSPARENT);SetTextColor(dc,RGB(207,215,226));SelectObject(dc,font);
        for(int j=offset/176*columns;j<count;j++){
            int top=j/columns*176-offset,left=j%columns*cell;
            if(top>=r.bottom)break;
            Tile *t=&cache[j%192];
            if(t->key!=j){
                if(t->bmp)DeleteObject(t->bmp);
                t->key=j;t->bmp=thumb(paths[j],240,180);
            }
            RECT box={left+6,top+6,left+cell-6,top+143};fit(dc,t->bmp,box);
            box.top=top+146;box.bottom=top+174;
            DrawText(dc,PathFindFileName(paths[j]),-1,&box,DT_CENTER|DT_SINGLELINE|DT_END_ELLIPSIS|DT_NOPREFIX);
        }
        EndPaint(h,&ps);return 0;
    }
    return DefWindowProc(h,m,w,l);
}
static void layout(HWND h){
    RECT r;GetClientRect(h,&r);int width=max(760,r.right),height=max(400,r.bottom);
    MoveWindow(ctl[OPEN],10,10,112,30,1);MoveWindow(ctl[PARENT],128,10,76,30,1);
    MoveWindow(ctl[PATHBOX],212,10,width-330,30,1);MoveWindow(ctl[REFRESH],width-110,10,100,30,1);
    MoveWindow(ctl[DEEP],12,49,194,26,1);MoveWindow(ctl[MANUAL],12,79,194,26,1);
    MoveWindow(ctl[QUERY],212,48,width-655,30,1);
    for(int i=MODE;i<=ORDER;i++)MoveWindow(ctl[i],width-435+(i-MODE)*142,48,138,220,1);
    MoveWindow(ctl[DIRS],10,112,194,height-156,1);MoveWindow(ctl[GRID],212,88,width-222,height-132,1);
    MoveWindow(ctl[STATUS],12,height-34,width-20,28,1);
}
static void navigate(LPCWSTR path){
    if(path&&PathIsDirectory(path)){lstrcpyn(request,path,32768);pending=1;}
}
static LRESULT CALLBACK main_proc(HWND h,UINT m,WPARAM w,LPARAM l){
    if(m==WM_GETMINMAXINFO){((MINMAXINFO*)l)->ptMinTrackSize=(POINT){850,520};return 0;}
    if(m==WM_SIZE&&ctl[GRID])layout(h);
    if(m==WM_CTLCOLORSTATIC||m==WM_CTLCOLORLISTBOX){
        SetTextColor((HDC)w,RGB(255,205,149));SetBkColor((HDC)w,RGB(23,29,39));return (LRESULT)bg;
    }
    if(m==WM_DESTROY){quitting=TRUE;PostQuitMessage(0);return 0;}
    if(m==WM_TIMER&&!preview){KillTimer(h,w);if(!pending)pending=w==1?3:2;else SetTimer(h,w,300,NULL);return 0;}
    if(m==WM_COMMAND){
        int id=LOWORD(w),code=HIWORD(w);
        if(id==OPEN){
            BROWSEINFO b={0};b.hwndOwner=h;b.ulFlags=BIF_RETURNONLYFSDIRS|BIF_NEWDIALOGSTYLE;
            PIDLIST_ABSOLUTE pid=SHBrowseForFolder(&b);
            if(pid){wchar_t path[MAX_PATH];if(SHGetPathFromIDList(pid,path))navigate(path);CoTaskMemFree(pid);}
        }else if(id==PARENT)pending=4;
        else if(id==REFRESH)pending=2;
        else if(id==DEEP||id==MANUAL){watch_folder();KillTimer(h,2);pending=5;}
        else if(id==QUERY&&code==EN_CHANGE)SetTimer(h,1,240,NULL);
        else if(id>=MODE&&id<=ORDER&&code==CBN_SELCHANGE)pending=3;
        else if(id==DIRS&&code==LBN_DBLCLK){
            int d=(int)SendMessage(ctl[DIRS],LB_GETCURSEL,0,0);
            if(d>=0&&d<ndirs)navigate(dirs[d]);
        }
    }
    return DefWindowProc(h,m,w,l);
}
static void add(int i,LPCWSTR cls,LPCWSTR title,DWORD style){
    ctl[i]=CreateWindow(cls,title,WS_CHILD|WS_VISIBLE|style,0,0,10,10,win,(HMENU)(INT_PTR)i,GetModuleHandle(NULL),NULL);
    SendMessage(ctl[i],WM_SETFONT,(WPARAM)font,TRUE);
}
static void combo(int i,LPCWSTR a,LPCWSTR b,LPCWSTR c,LPCWSTR d){
    add(i,L"COMBOBOX",L"",CBS_DROPDOWNLIST|WS_VSCROLL);
    LPCWSTR choices[]={a,b,c,d};
    for(int j=0;j<4;j++)SendMessage(ctl[i],CB_ADDSTRING,0,(LPARAM)choices[j]);
    SendMessage(ctl[i],CB_SETCURSEL,0,0);
}
int32_t lantern_start(void){
    SetProcessDPIAware();OleInitialize(NULL);MFStartup(MF_VERSION,MFSTARTUP_FULL);
    bg=CreateSolidBrush(RGB(23,29,39));font=CreateFont(-16,0,0,0,FW_NORMAL,0,0,0,DEFAULT_CHARSET,0,0,CLEARTYPE_QUALITY,0,L"Segoe UI");
    WNDCLASS wc={0};wc.hInstance=GetModuleHandle(NULL);wc.hCursor=LoadCursor(NULL,IDC_ARROW);wc.hbrBackground=bg;
    wc.lpszClassName=L"LanternGrid";wc.lpfnWndProc=grid_proc;RegisterClass(&wc);
    wc.lpszClassName=L"LanternView";wc.lpfnWndProc=view_proc;RegisterClass(&wc);
    wc.lpszClassName=L"LanternBlood";wc.lpfnWndProc=main_proc;RegisterClass(&wc);
    win=CreateWindow(wc.lpszClassName,L"Lantern  /  Blood experiment",WS_OVERLAPPEDWINDOW|WS_CLIPCHILDREN,CW_USEDEFAULT,CW_USEDEFAULT,1280,840,NULL,NULL,wc.hInstance,NULL);
    if(!win)return 0;
    add(OPEN,L"BUTTON",L"Open folder",0);add(PARENT,L"BUTTON",L"Parent",0);add(REFRESH,L"BUTTON",L"Refresh",0);
    add(PATHBOX,L"EDIT",L"",WS_BORDER|ES_AUTOHSCROLL);add(QUERY,L"EDIT",L"",WS_BORDER|ES_AUTOHSCROLL);
    SendMessage(ctl[QUERY],EM_SETCUEBANNER,TRUE,(LPARAM)L"Search prompts or metadata");
    combo(MODE,L"Prompts only",L"All fields",L"Metadata",L"Filename");
    combo(KIND,L"All media",L"Images",L"Video",L"Audio");
    combo(ORDER,L"Name A-Z",L"Name Z-A",L"Newest first",L"Oldest first");
    add(DEEP,L"BUTTON",L"Include subfolders",BS_AUTOCHECKBOX);add(MANUAL,L"BUTTON",L"Manual indexing",BS_AUTOCHECKBOX);
    add(DIRS,L"LISTBOX",L"",LBS_NOTIFY|WS_VSCROLL|LBS_NOINTEGRALHEIGHT);
    add(STATUS,L"STATIC",L"",SS_LEFT|SS_NOPREFIX);add(GRID,L"LanternGrid",L"",WS_VSCROLL);
    layout(win);ShowWindow(win,SW_SHOW);UpdateWindow(win);return 1;
}
void lantern_mode(uint64_t flags){
    Button_SetCheck(ctl[DEEP],flags&1?BST_CHECKED:BST_UNCHECKED);
    Button_SetCheck(ctl[MANUAL],flags&2?BST_CHECKED:BST_UNCHECKED);
}
uint64_t lantern_event(uint8_t *buf,size_t len,uint64_t *flags){
    scroll_to(ctl[GRID],0);
    while(!quitting&&(!pending||preview)){
        DWORD n=watcher==INVALID_HANDLE_VALUE?0:1;
        DWORD wait=MsgWaitForMultipleObjects(n,&watcher,FALSE,INFINITE,QS_ALLINPUT);
        if(wait==WAIT_FAILED)break;
        if(n&&wait==WAIT_OBJECT_0){
            if(!FindNextChangeNotification(watcher)){FindCloseChangeNotification(watcher);watcher=INVALID_HANDLE_VALUE;}
            if(!Button_GetCheck(ctl[MANUAL]))SetTimer(win,2,1100,NULL);
        }
        MSG m;
        while(PeekMessage(&m,NULL,0,0,PM_REMOVE)){
            if(m.message==WM_QUIT){quitting=TRUE;break;}
            if(m.message==WM_KEYDOWN&&!preview){
                if(m.wParam==VK_F5){pending=2;continue;}
                if(m.wParam==VK_RETURN&&m.hwnd==ctl[PATHBOX]){wchar_t path[32768];GetWindowText(m.hwnd,path,32768);navigate(path);continue;}
                if(m.wParam==VK_ESCAPE){SetWindowText(ctl[QUERY],L"");continue;}
            }
            TranslateMessage(&m);DispatchMessage(&m);
        }
    }
    if(quitting){
        if(watcher!=INVALID_HANDLE_VALUE)FindCloseChangeNotification(watcher);
        lantern_reset();free(paths);clear_dirs();MFShutdown();OleUninitialize();return 0;
    }
    *flags=(Button_GetCheck(ctl[DEEP])?1:0)|(Button_GetCheck(ctl[MANUAL])?2:0)|
        (SendMessage(ctl[KIND],CB_GETCURSEL,0,0)<<2)|(SendMessage(ctl[MODE],CB_GETCURSEL,0,0)<<4)|(SendMessage(ctl[ORDER],CB_GETCURSEL,0,0)<<6);
    if(pending==3)GetWindowText(ctl[QUERY],request,32768);
    if(!WideCharToMultiByte(CP_UTF8,0,request,-1,(LPSTR)buf,(int)len,NULL,NULL))buf[0]=0;
    int event=pending;pending=0;return event;
}
