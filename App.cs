using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using Forms=System.Windows.Forms;

[assembly: System.Reflection.AssemblyProduct("Lantern")]
[assembly: System.Reflection.AssemblyVersion("2.2.0.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("2.2.0-beta.3")]
// Position can advance with audio alone. Require two visual changes so that
// the transition from a blank surface to a single frozen frame cannot pass.
sealed class VideoStartup {
 byte[] last;int changes;
 public bool Ready(byte[] frame,long elapsedMs){
  if(frame!=null){
   if(last!=null&&last.Length==frame.Length){
    for(int i=0;i<frame.Length;i++)if(last[i]!=frame[i]){changes++;break;}
   }
   last=frame;
  }
  return changes>=2||elapsedMs>=7000;
 }
}
sealed class Lantern:Window {
 static string Home=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LanternNative");
 static string DbPath=Path.Combine(Home,"Library.db"),Last=Path.Combine(Home,"Folder.txt");
 static readonly string VolumePath=Path.Combine(Home,"Volume.txt");
 static int volumePercent=80;
 internal static int ParseVolume(string value){
  int level;
  return Int32.TryParse(value,out level)&&level>=0&&level<=100?level:80;
 }
 static Brush ColorOf(string c){Brush b=(Brush)new BrushConverter().ConvertFromString(c);b.Freeze();return b;}
 static Brush Ink=ColorOf("#101217"),PanelColor=ColorOf("#191D25"),Card=ColorOf("#242A34"),Gold=ColorOf("#FFC080"),Soft=ColorOf("#BBC4D3");
 static Thickness Pad=new Thickness(9,6,9,6);
 static TextBlock Label(string s,Brush color,double size){
  return new TextBlock{Text=s,Foreground=color,FontSize=size,VerticalAlignment=VerticalAlignment.Center,Margin=Pad,TextTrimming=TextTrimming.CharacterEllipsis};
 }
 static Button Btn(string text,Action action,bool main=false){
  var b=new Button{Content=text,Padding=Pad,Background=main?Gold:Card,Foreground=main?Ink:Brushes.White,BorderThickness=new Thickness(0),Margin=new Thickness(3),Cursor=Cursors.Hand};
  b.Click+=delegate{try{action();}catch(Exception ex){Error(ex);}};return b;
 }
 static void Error(Exception ex){MessageBox.Show(ex.Message,"Lantern",MessageBoxButton.OK,MessageBoxImage.Warning);}
 static T Add<T>(DockPanel p,T c,Dock dock) where T:UIElement{DockPanel.SetDock(c,dock);p.Children.Add(c);return c;}
 static ComboBox Options(params string[] values){return new ComboBox{ItemsSource=values,SelectedIndex=0,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(3),Padding=Pad,MinWidth=110};}
 static TextBox Field(string text){return new TextBox{Text=text,Padding=Pad,Background=Ink,Foreground=Brushes.White,CaretBrush=Gold,BorderBrush=Card,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(3)};}
 static DispatcherTimer Timer(int ms,Action action){
  var t=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};
  t.Tick+=delegate{t.Stop();action();};return t;
 }
 static void Delay(DispatcherTimer t){t.Stop();t.Start();}
 string folder;
 TextBox location=Field(""),query=Field("");
 ComboBox kind=Options("All media","Images","Video","Audio"),scope=Options("All fields","Metadata","Filename","Prompts only"),order=Options("Name A–Z","Name Z–A","Newest first","Oldest first");
 TextBlock status=Label("Choose a folder to begin",Soft,13),count=Label("0 files",Gold,14);
 TextBlock currentFolder=Label("No folder open",Gold,15);
 static readonly string SettingsPath=Path.Combine(Home,"Settings.txt");
 bool automatic=true,recursive;
 readonly object scanGate=new object();
 List<string> scopePaths;
 TreeView dirs=new TreeView{Background=PanelColor,Foreground=Brushes.White,BorderThickness=new Thickness(0)};
 CheckBox include=new CheckBox{Content="Include subfolders",Foreground=Brushes.White,Margin=Pad};
 static readonly string[] SortKeys={"sort=name-asc","sort=name-desc","sort=newest","sort=oldest"};
 internal static int ReadSort(string[] lines){
  foreach(string line in lines){
   int value=Array.IndexOf(SortKeys,line);
   if(value>=0)return value;
  }
  return 0;
 }
 internal static void WriteSettings(string path,bool autoIndex,bool deep,int sort){
  File.WriteAllLines(path,new[]{autoIndex?"automatic":"manual",deep?"recursive":"single",SortKeys[sort]});
 }
 void SettingsPanel(DockPanel top){
  try{if(File.Exists(SettingsPath)){
   var lines=File.ReadAllLines(SettingsPath);
   order.SelectedIndex=ReadSort(lines);
   automatic=Array.IndexOf(lines,"manual")<0;recursive=Array.IndexOf(lines,"recursive")>=0;
  }}catch(IOException){}catch(UnauthorizedAccessException){}
  include.IsChecked=recursive;
  include.Click+=delegate{recursive=include.IsChecked==true;ApplySettings();};
  var menu=new ContextMenu();
  var auto=new MenuItem{Header="Automatic indexing",IsCheckable=true,IsChecked=automatic};
  var manual=new MenuItem{Header="Manual indexing (Refresh / F5)",IsCheckable=true,IsChecked=!automatic};
  Action<bool> change=delegate(bool enabled){
   auto.IsChecked=enabled;manual.IsChecked=!enabled;
   if(automatic!=enabled){automatic=enabled;ApplySettings();}
  };
  auto.Click+=delegate{change(true);};manual.Click+=delegate{change(false);};
  menu.Items.Add(auto);menu.Items.Add(manual);
  var button=Add(top,Btn("Settings ▾",delegate{menu.IsOpen=true;}),Dock.Right);
  menu.PlacementTarget=button;menu.Placement=PlacementMode.Bottom;
 }
 void ApplySettings(bool reopen=true){
  string warning=null;
  try{WriteSettings(SettingsPath,automatic,recursive,order.SelectedIndex);}
  catch(IOException){warning="Cannot save settings";}catch(UnauthorizedAccessException){warning="Cannot save settings";}
  if(reopen&&folder!=null)Open(folder,true);
  if(warning!=null)status.Text=warning;
 }
 TreeViewItem Branch(DirectoryInfo dir){
  var node=new TreeViewItem{Header=dir.Parent==null?dir.FullName:dir.Name,Tag=dir.FullName,ToolTip=dir.FullName,Foreground=Brushes.White};
  node.Items.Add("Loading…");
  node.Expanded+=delegate(object sender,RoutedEventArgs e){
   if(e.OriginalSource!=node||node.Items.Count!=1||!(node.Items[0] is string))return;
   Task.Run(delegate{
    var children=new List<DirectoryInfo>();bool failed=false;
    try{foreach(var d in dir.EnumerateDirectories())if(Database.CanDescend(d,Home))children.Add(d);}
    catch(IOException){failed=true;}catch(UnauthorizedAccessException){failed=true;}
    children.Sort((x,y)=>StringComparer.CurrentCultureIgnoreCase.Compare(x.Name,y.Name));
    UI(delegate{
     node.Items.Clear();
     foreach(var child in children)node.Items.Add(Branch(child));
     if(failed)node.Items.Add("Folder unavailable");
    });
   });
  };
  return node;
 }
 void TreeRoot(DirectoryInfo dir){
  dirs.Items.Clear();var root=Branch(dir);dirs.Items.Add(root);root.IsSelected=true;root.IsExpanded=true;
 }
 void RefreshNow(){if(folder!=null){TreeRoot(new DirectoryInfo(folder));Scan();}}
 Canvas grid=new Canvas{Background=Ink,ClipToBounds=true};
 ScrollBar scroll=new ScrollBar{Orientation=Orientation.Vertical,Minimum=0,SmallChange=1,Width=16};
 Slider zoom=new Slider{Minimum=120,Maximum=400,Value=220,Width=116,VerticalAlignment=VerticalAlignment.Center,Margin=Pad};
 List<Entry> results=new List<Entry>();
 DispatcherTimer debounce,refresh,renderDelay;
 FileSystemWatcher watch;
 CancellationTokenSource scanning,searching;
 int layout,cols=1,revision;
 bool closed,again,working,finding;
 int requested,finished;
 ProgressBar activity=MakeBar();
 TextBlock activityText=Label("",Gold,13),tips=Label("Ctrl+F  Search     F5  Refresh     Right-click  Options",Soft,12);
 static ProgressBar MakeBar(){
  return new ProgressBar{Minimum=0,Maximum=1,Height=7,Width=152,Margin=Pad,
   Foreground=Gold,Background=Card,BorderThickness=new Thickness(0),VerticalAlignment=VerticalAlignment.Center,Visibility=Visibility.Collapsed};
 }
 void UpdateActivity(){
  bool busy=working||finding||finished<requested;
  tips.Visibility=busy?Visibility.Collapsed:Visibility.Visible;
  activityText.Visibility=activity.Visibility=busy?Visibility.Visible:Visibility.Collapsed;
  activity.IsIndeterminate=working||finding;
  if(!busy)return;
  if(working||finding){
   activityText.Text=working?(finding?"Scanning + searching":"Scanning"):"Searching";
  }else{
   activityText.Text="Previews  "+finished+" / "+requested;
   activity.Maximum=requested;activity.Value=finished;
  }
 }
 readonly object guard=new object();
 Queue<Action> jobs=new Queue<Action>();
 Dictionary<string,BitmapSource> images=new Dictionary<string,BitmapSource>();
 Queue<string> recent=new Queue<string>();
 [STAThread] public static int Main(string[] args){
  if(args.Length>0&&args[0]=="--test")return Checks.Run();
  try{
   Directory.CreateDirectory(Home);
   try{if(File.Exists(VolumePath))volumePercent=ParseVolume(File.ReadAllText(VolumePath));}
   catch(IOException){}catch(UnauthorizedAccessException){}
   using(var db=new Database(DbPath))db.Init();
   var app=new Application();
   var win=new Lantern();
   win.Loaded+=delegate{
    string dir=args.Length>0?args[0]:File.Exists(Last)?File.ReadAllText(Last):"";
    if(Directory.Exists(dir))win.Open(dir);else win.Render();
   };
   return app.Run(win);
  }catch(Exception e){Error(e);return 1;}
 }
 public Lantern(){
  Title="Lantern   /   2.2 Beta 3";Width=1280;Height=840;MinWidth=940;MinHeight=570;Background=Ink;Foreground=Brushes.White;
  WindowStartupLocation=WindowStartupLocation.CenterScreen;FontFamily=new FontFamily("Segoe UI");FontSize=14;
  var shell=new DockPanel{Margin=new Thickness(10)};Content=shell;
  var top=Add(shell,new DockPanel{Background=PanelColor,Margin=new Thickness(0,0,0,6)},Dock.Top);
  Add(top,Label("  LANTERN  ",Gold,20),Dock.Left);
  Add(top,Btn("Open folder",Pick,true),Dock.Left);
  Add(top,Btn("↑ Parent",delegate{if(folder!=null){var p=Directory.GetParent(folder);if(p!=null)Open(p.FullName);}}),Dock.Left);
  SettingsPanel(top);Add(top,Btn("Refresh",RefreshNow),Dock.Right);
  Add(top,location,Dock.Left);location.ToolTip="Enter a local folder path";
  location.KeyDown+=delegate(object o,KeyEventArgs e){if(e.Key==Key.Enter)Open(location.Text.Trim().Trim('"'));};
  var bar=Add(shell,new DockPanel(),Dock.Top);
  Add(bar,Label("Search",Soft,14),Dock.Left);Add(bar,zoom,Dock.Right);Add(bar,order,Dock.Right);
  Add(bar,kind,Dock.Right);Add(bar,scope,Dock.Right);Add(bar,query,Dock.Left);
  scope.SelectedItem="Prompts only";
  scope.ToolTip="Prompts only searches recognized positive prompt text. Use Metadata for the full workflow.";
  query.ToolTip="All words must match. Use double quotes for whole words or phrases. Ctrl+F";
  var bottom=Add(shell,new DockPanel{Background=PanelColor},Dock.Bottom);
  Add(bottom,count,Dock.Left);Add(bottom,tips,Dock.Right);
  Add(bottom,activity,Dock.Right);Add(bottom,activityText,Dock.Right);UpdateActivity();Add(bottom,status,Dock.Left);
  var side=Add(shell,new DockPanel{Width=242,Background=PanelColor,Margin=new Thickness(0,6,6,6)},Dock.Left);
  Add(side,Label("CURRENT FOLDER",Soft,12),Dock.Top);
  currentFolder.FontWeight=FontWeights.SemiBold;currentFolder.TextWrapping=TextWrapping.Wrap;currentFolder.MaxHeight=62;
  Add(side,currentFolder,Dock.Top);
  // Keep the folder selection legible across focus changes. Older WPF
  // templates use ControlBrush for the inactive selection.
  var activeFolder=ColorOf("#245A86");
  var inactiveFolder=ColorOf("#424F63");
  dirs.Resources[SystemColors.HighlightBrushKey]=activeFolder;
  dirs.Resources[SystemColors.HighlightTextBrushKey]=Brushes.White;
  dirs.Resources[SystemColors.InactiveSelectionHighlightBrushKey]=inactiveFolder;
  dirs.Resources[SystemColors.InactiveSelectionHighlightTextBrushKey]=Brushes.White;
  dirs.Resources[SystemColors.ControlBrushKey]=inactiveFolder;
  Add(side,include,Dock.Top);Add(side,dirs,Dock.Left);
  dirs.SelectedItemChanged+=delegate{
   var node=dirs.SelectedItem as TreeViewItem;
   if(node!=null&&(string)node.Tag!=folder)Open((string)node.Tag,true);
  };
  Add(shell,scroll,Dock.Right);Add(shell,grid,Dock.Left);
  debounce=Timer(260,Find);refresh=Timer(1100,delegate{if(!automatic)return;if(working)again=true;else Scan();});renderDelay=Timer(28,Render);
  query.TextChanged+=delegate{Delay(debounce);};
  order.SelectionChanged+=delegate{if(order.SelectedIndex>=0){ApplySettings(false);Find();}};
  foreach(var box in new[]{kind,scope})box.SelectionChanged+=delegate{Find();};
  grid.SizeChanged+=delegate{Delay(renderDelay);};zoom.ValueChanged+=delegate{Delay(renderDelay);};
  scroll.ValueChanged+=delegate{Delay(renderDelay);};
  grid.MouseWheel+=delegate(object o,MouseWheelEventArgs e){scroll.Value-=Math.Sign(e.Delta)*Math.Max(1,Math.Abs(e.Delta)/120);};
  PreviewKeyDown+=delegate(object o,KeyEventArgs e){
   if(e.Key==Key.F&&Keyboard.Modifiers==ModifierKeys.Control){query.Focus();query.SelectAll();e.Handled=true;}
   if(e.Key==Key.F5)RefreshNow();
   if(e.Key==Key.Escape)query.Clear();
   if(!(Keyboard.FocusedElement is TextBox)){
    if(e.Key==Key.Home)scroll.Value=0;if(e.Key==Key.End)scroll.Value=scroll.Maximum;
    if(e.Key==Key.PageDown)scroll.Value+=scroll.LargeChange;if(e.Key==Key.PageUp)scroll.Value-=scroll.LargeChange;
   }
  };
  Closed+=delegate{if(watch!=null)watch.Dispose();if(scanning!=null)scanning.Cancel();if(searching!=null)searching.Cancel();lock(guard){closed=true;jobs.Clear();Monitor.PulseAll(guard);}};
  for(int j=0;j<3;j++){var th=new Thread(Work){IsBackground=true};th.SetApartmentState(ApartmentState.STA);th.Start();}
 }
 void UI(Action a){if(!Dispatcher.HasShutdownStarted)Dispatcher.BeginInvoke(a);}
 void Pick(){
  using(var dlg=new Forms.FolderBrowserDialog{Description="Choose a media folder",ShowNewFolderButton=false,SelectedPath=folder??""})
   if(dlg.ShowDialog()==Forms.DialogResult.OK)Open(dlg.SelectedPath);
 }
 void Open(string path,bool keepTree=false){
  try{
   var dir=new DirectoryInfo(path);if(!dir.Exists){status.Text="Folder unavailable";return;}
   if(dir.FullName.TrimEnd(Path.DirectorySeparatorChar).Equals(Home,StringComparison.OrdinalIgnoreCase)){status.Text="Choose a media folder outside the index directory.";return;}
   if(watch!=null){watch.Dispose();watch=null;}
   refresh.Stop();again=false;folder=dir.Parent==null?dir.FullName:dir.FullName.TrimEnd(Path.DirectorySeparatorChar);location.Text=folder;
   currentFolder.Text=dir.Parent==null?folder:dir.Name;currentFolder.ToolTip=folder;
   try{File.WriteAllText(Last,folder);}catch(IOException){}
   if(searching!=null)searching.Cancel();
   results.Clear();scroll.Value=0;scopePaths=null;if(!keepTree)TreeRoot(dir);Render();Find();Scan(automatic);
   if(!automatic)return;
   try{
    watch=new FileSystemWatcher(folder){IncludeSubdirectories=recursive,NotifyFilter=NotifyFilters.FileName|NotifyFilters.DirectoryName|NotifyFilters.LastWrite|NotifyFilters.Size};
    FileSystemEventHandler changed=delegate(object sender,FileSystemEventArgs e){if(e.ChangeType!=WatcherChangeTypes.Changed||Entry.TypeOf(e.FullPath)!=0)UI(delegate{if(sender==watch&&automatic)Delay(refresh);});};
    watch.Created+=changed;watch.Changed+=changed;watch.Deleted+=changed;
    watch.Renamed+=delegate(object sender,RenamedEventArgs e){UI(delegate{if(sender==watch&&automatic)Delay(refresh);});};watch.Error+=delegate(object sender,ErrorEventArgs e){UI(delegate{if(sender==watch&&automatic)Delay(refresh);});};watch.EnableRaisingEvents=true;
   }catch(Exception){status.Text="Use F5 to refresh";}
  }catch(Exception ex){Error(ex);}
 }
 void Scan(){Scan(true);}
 void Scan(bool index){
  if(folder==null)return;
  if(scanning!=null)scanning.Cancel();scanning=new CancellationTokenSource();
  var token=scanning.Token;string path=folder;working=true;int version=++revision;bool deep=recursive;
  status.Text=index?"Checking folder…":"Loading saved index…";UpdateActivity();
  Task.Run(delegate{
   string error=null;int skipped=0;
   try{
    lock(scanGate){
     token.ThrowIfCancellationRequested();
     var paths=Database.Folders(path,deep,Home,token,out skipped);
     UI(delegate{if(version==revision){scopePaths=deep?paths:null;if(deep)Find();}});
     if(index)using(var db=new Database(DbPath)){
      var timer=Stopwatch.StartNew();
      for(int i=0;i<paths.Count;i++){
       token.ThrowIfCancellationRequested();
       string prefix=deep?(i+1)+" / "+paths.Count+" folders   ·   ":"";
       try{
        db.Scan(paths[i],token,delegate(string msg){
         bool update=timer.ElapsedMilliseconds>1800;
         if(deep&&!update&&i+1<paths.Count)return;
         if(update)timer.Restart();
         UI(delegate{if(version==revision){status.Text=prefix+msg;if(update&&results.Count==0&&query.Text.Length==0)Find();}});
        });
       }catch(UnauthorizedAccessException){db.CancelScan();skipped++;}
       catch(IOException ex){if(ex.Message.StartsWith("Index:"))throw;db.CancelScan();skipped++;}
      }
     }
    }
   }catch(OperationCanceledException){return;}catch(Exception ex){error=ex.Message;}
   UI(delegate{
    if(version!=revision)return;
    working=false;
    if(error!=null)status.Text=error;
    else if(skipped>0)status.Text="Skipped "+skipped+" inaccessible folder operations";
    else if(!automatic)status.Text="Manual indexing   ·   Refresh or F5 to update";
    else if(deep)status.Text="Ready   ·   "+scopePaths.Count+" folders";
    Find();if(automatic&&again){again=false;Delay(refresh);}
   });
  });
 }
 readonly object searchGate=new object();
 void Find(){
  if(folder==null)return;
  if(searching!=null)searching.Cancel();searching=new CancellationTokenSource();var token=searching.Token;
  var paths=scopePaths;string path=folder,q=query.Text;int type=kind.SelectedIndex,field=scope.SelectedIndex,sort=order.SelectedIndex;
  finding=true;UpdateActivity();count.Text="Searching…";
  Task.Run(delegate{
   try{
    List<Entry> found;
    lock(searchGate){token.ThrowIfCancellationRequested();using(var db=new Database(DbPath))found=db.Find(path,q,type,field,sort,token,paths);}
    UI(delegate{if(token.IsCancellationRequested)return;
     bool keep=results.Count>0&&q==lastQuery&&type==lastKind&&field==lastScope&&sort==lastOrder;
     results=found;lastQuery=q;lastKind=type;lastOrder=sort;lastScope=field;
     finding=false;if(!keep)scroll.Value=0;count.Text=found.Count.ToString("N0")+" files";Render();});
   }catch(OperationCanceledException){}catch(Exception ex){string msg=ex.Message;UI(delegate{if(!token.IsCancellationRequested){
     finding=false;count.Text=results.Count.ToString("N0")+" files";status.Text=msg;UpdateActivity();
    }});}
  });
 }
 string lastQuery;int lastKind,lastOrder,lastScope;
 void Work(){
  while(true){Action job;lock(guard){while(!closed&&jobs.Count==0)Monitor.Wait(guard);if(closed)return;job=jobs.Dequeue();}try{job();}catch(Exception){}}
 }
 void Render(){
  int gen=++layout;requested=finished=0;UpdateActivity();grid.Children.Clear();lock(guard)jobs.Clear();
  double w=grid.ActualWidth,h=grid.ActualHeight;if(w<10||h<10)return;
  cols=Math.Max(1,(int)(w/zoom.Value));double tw=w/cols,th=tw+28;
  int rows=Math.Max(1,(int)(h/th));scroll.Maximum=Math.Max(0,(results.Count+cols-1)/cols-rows);scroll.ViewportSize=scroll.LargeChange=rows;
  int start=(int)Math.Round(scroll.Value)*cols;
  if(results.Count==0){
   var text=Label(folder==null?"Open a folder to explore your media.":working?"Checking media…":finding?"Searching…":!automatic?"Manual indexing · Refresh or F5 to update":"No matching files in this folder.",Soft,18);
   Canvas.SetTop(text,55);Canvas.SetLeft(text,25);grid.Children.Add(text);return;
  }
  for(int i=start;i<Math.Min(start+cols*(rows+1),results.Count);i++){
   int idx=i;var item=results[idx];var box=new DockPanel{Background=PanelColor};
   var label=Label(item.Name,Soft,12);label.ToolTip=item.Path;Add(box,label,Dock.Bottom);
   var frame=new Grid();box.Children.Add(frame);
   var placeholder=Label(new[]{"","IMAGE","▶  VIDEO","♫  AUDIO"}[item.Kind],Gold,15);placeholder.HorizontalAlignment=HorizontalAlignment.Center;frame.Children.Add(placeholder);
   var img=new Image{Stretch=Stretch.Uniform};frame.Children.Add(img);
   if(item.Kind!=1){var badge=Label(item.Kind==2?"▶  VIDEO":"♫  AUDIO",Gold,11);badge.VerticalAlignment=VerticalAlignment.Top;badge.HorizontalAlignment=HorizontalAlignment.Left;badge.Background=Ink;badge.Padding=new Thickness(6,3,6,3);frame.Children.Add(badge);}
   var tile=new Border{Child=box,Width=tw-10,Height=th-10,BorderThickness=new Thickness(1),BorderBrush=Card,Cursor=Cursors.Hand,ToolTip=item.Path};
   Canvas.SetLeft(tile,5+(i-start)%cols*tw);Canvas.SetTop(tile,5+(i-start)/cols*th);grid.Children.Add(tile);
   tile.MouseEnter+=delegate{tile.BorderBrush=Gold;};tile.MouseLeave+=delegate{tile.BorderBrush=Card;};
   var snapshot=results;
   Wire(tile,item,delegate{new Viewer(this,snapshot,idx).ShowDialog();});
   var menu=new ContextMenu();tile.ContextMenu=menu;
   Menu(menu,"Show in folder",delegate{Preview.Reveal(item.Path);});
   Menu(menu,"Open in default app",delegate{Launch(item.Path);});
   Menu(menu,"Copy path",delegate{Clipboard.SetText(item.Path);});
   string key=item.Path+"|"+item.Stamp+"|"+item.Size;BitmapSource cached;
   if(images.TryGetValue(key,out cached)){placeholder.Visibility=Visibility.Hidden;img.Source=cached;continue;}
   requested++;lock(guard){jobs.Enqueue(delegate{
    BitmapSource pic=null;
    try{pic=Preview.Thumb(item);}catch(Exception){/* Keep the media type placeholder. */}
    UI(delegate{if(gen!=layout)return;finished++;UpdateActivity();if(pic==null)return;placeholder.Visibility=Visibility.Hidden;img.Source=pic;
     if(!images.ContainsKey(key)){images.Add(key,pic);recent.Enqueue(key);if(recent.Count>120)images.Remove(recent.Dequeue());}
    });
   });Monitor.Pulse(guard);}
  }
  UpdateActivity();
 }
 static void Menu(ContextMenu m,string caption,Action action){var x=new MenuItem{Header=caption};x.Click+=delegate{try{action();}catch(Exception e){Error(e);}};m.Items.Add(x);}
 static void Launch(string path){if(Entry.TypeOf(path)>0)Process.Start(new ProcessStartInfo(path){UseShellExecute=true});}
 static void Wire(UIElement el,Entry item,Action open){
  Point start=new Point();bool down=false;
  el.MouseLeftButtonDown+=delegate(object o,MouseButtonEventArgs e){start=e.GetPosition(el);down=true;el.CaptureMouse();e.Handled=true;};
  el.LostMouseCapture+=delegate{down=false;};
  el.MouseMove+=delegate(object o,MouseEventArgs e){
   if(!down||e.LeftButton!=MouseButtonState.Pressed)return;
   Point p=e.GetPosition(el);
   if(Math.Abs(p.X-start.X)>SystemParameters.MinimumHorizontalDragDistance||Math.Abs(p.Y-start.Y)>SystemParameters.MinimumVerticalDragDistance){
    down=false;el.ReleaseMouseCapture();try{Preview.Drag(el,item);}catch(Exception ex){Error(ex);}
   }
  };
  el.MouseLeftButtonUp+=delegate{bool click=down;down=false;el.ReleaseMouseCapture();if(click&&open!=null)open();};
 }
 sealed class Viewer:Window{
  List<Entry> items;int pos,version;string workflow;
  string rawText="",indexedText="";
  ComboBox inspect=Options("File metadata","Indexed prompt");
  Button copy;
  void DisplayText(){
   bool prompt=inspect.SelectedIndex==1;
   string value=prompt?indexedText:rawText;
   meta.Text=reading?"Reading…":value==null?"Not indexed yet. Wait for Ready, then reopen this file.":value.Length>0?value:prompt?"No positive prompt recognized. Check File metadata for the original workflow.":"No supported tags found.";
   meta.Select(0,0);meta.ScrollToVerticalOffset(0);
   copy.Content=prompt?"Copy indexed prompt":"Copy metadata";
   copy.IsEnabled=!reading&&!String.IsNullOrEmpty(value);
  }
  TextBox meta=Field("");TextBlock stats=Label("",Soft,13);
  Button save,prev,next;DockPanel side;Grid stage=new Grid{Background=Brushes.Black};
  MediaElement media;Slider seek=new Slider{Minimum=0,Maximum=1,Margin=Pad,VerticalAlignment=VerticalAlignment.Center};
  Button playButton;bool rewound;
  DockPanel playback;DispatcherTimer clock,prime;bool playing,ticking;
  TextBlock time=Label("0:00",Soft,12);
  ProgressBar loading=MakeBar();
  bool opening,reading;
  void ViewerActivity(){
   loading.IsIndeterminate=opening||reading;
   loading.Visibility=loading.IsIndeterminate?Visibility.Visible:Visibility.Collapsed;
   loading.ToolTip=opening?"Opening media…":"Reading metadata…";
  }
  public Viewer(Window owner,List<Entry> files,int index){
   Owner=owner;items=files;Width=Math.Max(930,owner.ActualWidth*.96);Height=Math.Max(520,owner.ActualHeight*.95);
   MinWidth=900;MinHeight=450;WindowStartupLocation=WindowStartupLocation.CenterOwner;Background=Ink;Foreground=Brushes.White;FontSize=14;
   var shell=new DockPanel{Margin=new Thickness(9)};Content=shell;
   var bar=Add(shell,new DockPanel(),Dock.Top);
   prev=Add(bar,Btn("←",delegate{ShowItem(pos-1);}),Dock.Left);next=Add(bar,Btn("→",delegate{ShowItem(pos+1);}),Dock.Left);
   Add(bar,Btn("Show in folder",delegate{Preview.Reveal(items[pos].Path);}),Dock.Left);
   Add(bar,Btn("Open externally",delegate{Launch(items[pos].Path);}),Dock.Left);
   Add(bar,Btn("Details",delegate{side.Visibility=side.IsVisible?Visibility.Collapsed:Visibility.Visible;}),Dock.Left);
   Add(bar,Btn("Close",Close,true),Dock.Right);loading.Width=84;Add(bar,loading,Dock.Right);Add(bar,stats,Dock.Left);
   side=Add(shell,new DockPanel{Width=Math.Min(470,Width*.34),Background=PanelColor,Margin=new Thickness(7,6,0,0)},Dock.Right);
   Add(side,inspect,Dock.Top);
   save=Add(side,Btn("Save workflow JSON",Save),Dock.Bottom);
   copy=Add(side,Btn("Copy metadata",delegate{Clipboard.SetText(meta.Text);}),Dock.Bottom);
   inspect.SelectionChanged+=delegate{DisplayText();};
   meta.IsReadOnly=true;meta.TextWrapping=TextWrapping.Wrap;meta.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;meta.VerticalContentAlignment=VerticalAlignment.Top;
   meta.FontFamily=new FontFamily("Consolas");meta.FontSize=13;side.Children.Add(meta);
   playback=Add(shell,new DockPanel(),Dock.Bottom);
   playButton=Add(playback,Btn("Play",Toggle),Dock.Left);Add(playback,time,Dock.Right);
   var volumeLabel=Add(playback,Label("Volume "+volumePercent+"%",Soft,13),Dock.Right);
   volumeLabel.Width=92;
   var volume=Add(playback,new Slider{Minimum=0,Maximum=100,Value=volumePercent,
    IsSnapToTickEnabled=true,TickFrequency=1,SmallChange=1,LargeChange=10,IsMoveToPointEnabled=true,
    Width=110,VerticalAlignment=VerticalAlignment.Center,Margin=Pad,ToolTip="Playback volume"},Dock.Right);
   System.Windows.Automation.AutomationProperties.SetName(volume,"Playback volume");
   bool volumeChanged=false;
   volume.ValueChanged+=delegate{
    volumeChanged=true;volumePercent=(int)Math.Round(volume.Value);
    volumeLabel.Text="Volume "+volumePercent+"%";
    if(media!=null)media.Volume=volumePercent/100.0;
   };
   Add(playback,seek,Dock.Left);
   seek.ValueChanged+=delegate{if(!ticking&&media!=null&&media.NaturalDuration.HasTimeSpan)media.Position=TimeSpan.FromSeconds(seek.Value);};
   clock=Timer(350,delegate{if(media==null)return;clock.Start();if(seek.IsMouseCaptureWithin)return;ticking=true;
    seek.Value=media.Position.TotalSeconds;time.Text=Fmt(media.Position)+" / "+Fmt(TimeSpan.FromSeconds(seek.Maximum));ticking=false;});
   shell.Children.Add(stage);
   PreviewKeyDown+=delegate(object o,KeyEventArgs e){
    if(e.Key==Key.Escape){Close();return;}
    if(volume.IsKeyboardFocusWithin&&(e.Key==Key.Left||e.Key==Key.Right))return;
    if(e.Key==Key.Left)ShowItem(pos-1);else if(e.Key==Key.Right)ShowItem(pos+1);else if(e.Key==Key.Space)Toggle();else return;
    e.Handled=true;
   };
   Closed+=delegate{
    version++;Stop();
    if(volumeChanged){
     try{File.WriteAllText(VolumePath,volumePercent.ToString());}
     catch(IOException){}catch(UnauthorizedAccessException){}
    }
   };
   ShowItem(index);
  }
  static string Fmt(TimeSpan t){return ((int)t.TotalMinutes)+":"+t.Seconds.ToString("00");}
  static byte[] SampleFrame(MediaElement p){
   if(p.ActualWidth<1||p.ActualHeight<1)return null;
   try{
    var frame=new RenderTargetBitmap(32,18,96,96,PixelFormats.Pbgra32);
    var visual=new DrawingVisual();
    using(var dc=visual.RenderOpen())dc.DrawRectangle(new VisualBrush(p){Stretch=Stretch.Fill},null,new Rect(0,0,32,18));
    frame.Render(visual);
    var pixels=new byte[32*18*4];
    frame.CopyPixels(pixels,32*4,0);
    return pixels;
   }catch(InvalidOperationException){return null;}
    catch(System.Runtime.InteropServices.COMException){return null;}
    catch(NotSupportedException){return null;}
  }
  void UpdatePlay(){
   playButton.Content=opening?(playing?"Play queued · Cancel":"Play · Loading…"):(playing?"Pause":"Play");
  }
  void Toggle(){
   if(media==null)return;
   playing=!playing;UpdatePlay();
   if(opening)return; // Remember Play or Pause while the video is warming up.
   if(playing)media.Play();else media.Pause();
  }
  string previewPath;
  CancellationTokenSource copying;
  static void RemovePreview(string path){
   if(path==null)return;
   try{File.Delete(path);}catch(IOException){}catch(UnauthorizedAccessException){}
  }
  void Failed(MediaElement player,Exception error,bool retry){
   if(media!=player)return;
   string why=error==null?"Unknown Windows media error":String.Format("0x{0:X8}   {1}",error.HResult,error.Message);
   bool resume=playing;
   Stop();playButton.IsEnabled=false;seek.IsEnabled=false;
   var item=items[pos];
   if(retry||item.Kind!=2){
    opening=false;playButton.Content="Play";ViewerActivity();
    var message=Label("Playback failed. Use Open externally.\n"+why,Gold,15);
    message.TextWrapping=TextWrapping.Wrap;message.ToolTip=why;stage.Children.Add(message);
    return;
   }
   int ticket=version;
   opening=true;ViewerActivity();playButton.Content="Retrying…";
   copying=new CancellationTokenSource();var token=copying.Token;
   Task.Run(delegate{
    string copy=null;
    try{copy=Metadata.PlaybackCopy(item.Path,Home,token);}
    catch(OperationCanceledException){return;}catch(IOException){}catch(UnauthorizedAccessException){}
    if(token.IsCancellationRequested){RemovePreview(copy);return;}
    Dispatcher.BeginInvoke(new Action(delegate{
     if(version!=ticket||token.IsCancellationRequested){RemovePreview(copy);return;}
     ShowItem(pos,copy??item.Path,resume);
    }));
   });
  }
  void StopPrime(){if(prime!=null){prime.Stop();prime=null;}}
  void Stop(){
   StopPrime();clock.Stop();var old=media;media=null;playing=false;
   if(copying!=null){copying.Cancel();copying=null;}
   if(old!=null)old.Close();
   RemovePreview(previewPath);previewPath=null;
   stage.Children.Clear();
  }
  void Ready(MediaElement p){
   if(media!=p||!opening)return;
   StopPrime();
   p.Pause();
   if(p.IsMuted&&!rewound)p.Position=TimeSpan.Zero;
   // Let WPF commit the paused frame before honoring a queued Play.
   Dispatcher.BeginInvoke(DispatcherPriority.Loaded,new Action(delegate{
    if(media!=p||!opening)return;
    p.IsMuted=false;opening=false;UpdatePlay();ViewerActivity();
    if(p.NaturalDuration.HasTimeSpan){
     seek.Maximum=p.NaturalDuration.TimeSpan.TotalSeconds;
     seek.IsEnabled=seek.Maximum>0;clock.Start();
    }
    if(playing)p.Play();
   }));
  }
  void ShowItem(int index,string retryPath=null,bool resume=false){
   if(index<0||index>=items.Count)return;
   int key=++version;Stop();pos=index;var file=items[pos];
   if(retryPath!=null&&retryPath!=file.Path)previewPath=retryPath;
   playing=resume;
   prev.IsEnabled=pos>0;next.IsEnabled=pos+1<items.Count;
   Title=file.Name+"   ·   "+(pos+1)+" / "+items.Count+"   —   Lantern";
   stats.Text=(file.Size/1048576.0).ToString("0.00")+" MB";workflow=null;save.IsEnabled=false;
   opening=reading=true;ViewerActivity();DisplayText();playback.Visibility=file.Kind==1?Visibility.Collapsed:Visibility.Visible;
   if(file.Kind==1){
    var pic=new Image{Stretch=Stretch.Uniform,Cursor=Cursors.Hand};
    var host=new ScrollViewer{Content=pic,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Disabled};
    stage.Children.Add(host);
    Wire(pic,file,delegate{
     bool fit=pic.Stretch==Stretch.Uniform;pic.Stretch=fit?Stretch.None:Stretch.Uniform;
     host.HorizontalScrollBarVisibility=host.VerticalScrollBarVisibility=fit?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled;
    });
    Task.Run(delegate{
     try{var bmp=Preview.Decode(file.Path,0);Dispatcher.BeginInvoke(new Action(delegate{if(version==key){opening=false;ViewerActivity();pic.Source=bmp;stats.Text=bmp.PixelWidth+" × "+bmp.PixelHeight+"   ·   "+stats.Text;}}));}
     catch(Exception){Dispatcher.BeginInvoke(new Action(delegate{if(version==key){opening=false;ViewerActivity();stage.Children.Add(Label("Preview unavailable. Use Open externally.",Gold,16));}}));}
    });
   }else{
    seek.IsEnabled=false;seek.Value=0;seek.Maximum=1;time.Text="0:00";
    bool video=file.Kind==2;bool warm=video&&retryPath==null;
    var p=new MediaElement{LoadedBehavior=MediaState.Manual,UnloadedBehavior=MediaState.Close,
     Stretch=Stretch.Uniform,Volume=volumePercent/100.0,IsMuted=warm,ScrubbingEnabled=warm};
    media=p;rewound=false;playButton.IsEnabled=true;UpdatePlay();
    p.MediaOpened+=delegate{
     if(media!=p||!opening)return;
     if(!warm){Ready(p);return;}
     var elapsed=Stopwatch.StartNew();
     var startup=new VideoStartup();
     prime=Timer(120,delegate{
      if(media!=p||!opening||prime==null)return;
      long ms=elapsed.ElapsedMilliseconds;
      if(startup.Ready(rewound?null:SampleFrame(p),ms)){Ready(p);return;}
      // Avoid silently playing a long stretch of a static introduction.
      if(!rewound&&ms>=1200){rewound=true;p.Pause();p.Position=TimeSpan.Zero;}
      if(media==p&&prime!=null)prime.Start();
     });
     prime.Start();
    };
    p.MediaEnded+=delegate{
     if(media!=p)return;
     if(opening){if(prime!=null&&!rewound){rewound=true;p.Pause();p.Position=TimeSpan.Zero;}return;}
     p.Pause();p.Position=TimeSpan.Zero;playing=false;UpdatePlay();
    };
    p.MediaFailed+=delegate(object sender,ExceptionRoutedEventArgs e){Failed(p,e.ErrorException,retryPath!=null);};
    RoutedEventHandler loaded=null;
    loaded=delegate{
     p.Loaded-=loaded;
     if(media!=p)return;
     p.Source=new Uri(retryPath??file.Path,UriKind.Absolute);
     if(warm)p.Play();else p.Pause();
    };
    p.Loaded+=loaded;
    stage.Children.Add(p);
    if(!video){var song=Label("♫    "+file.Name,Gold,22);song.HorizontalAlignment=HorizontalAlignment.Center;stage.Children.Add(song);}
   }
   Task.Run(delegate{
    string text,wf=null,indexed=null;
    try{using(var db=new Database(DbPath))indexed=db.IndexedPrompt(file);}catch(IOException){}
    try{text=Metadata.Read(file.Path);wf=Metadata.Workflow(text);}catch(Exception e){text=e.Message;}
    Dispatcher.BeginInvoke(new Action(delegate{if(version!=key)return;reading=false;ViewerActivity();rawText=text;indexedText=indexed;DisplayText();workflow=wf;save.IsEnabled=wf!=null;}));
   });
  }
  void Save(){
   if(workflow==null)return;
   var dialog=new Microsoft.Win32.SaveFileDialog{FileName=Path.GetFileNameWithoutExtension(items[pos].Name)+".workflow.json",Filter="Workflow (*.json)|*.json",OverwritePrompt=true};
   if(dialog.ShowDialog(this)==true)File.WriteAllText(dialog.FileName,workflow,new System.Text.UTF8Encoding(false));
  }
 }
}
