using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;

static class Preview {
 [StructLayout(LayoutKind.Sequential)] struct Size2 {public int X,Y;}
 [ComImport,Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface IFactory {[PreserveSig] int GetImage(Size2 size,uint flags,out IntPtr bitmap);}
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int SHCreateItemFromParsingName(string path,IntPtr ctx,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out IFactory factory);
 [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr handle);
 [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int SHParseDisplayName(string name,IntPtr ctx,out IntPtr pidl,uint flags,IntPtr attrs);
 [DllImport("shell32.dll",ExactSpelling=true)] static extern IntPtr ILFindLastID(IntPtr id);
 [DllImport("shell32.dll",ExactSpelling=true)] static extern int SHOpenFolderAndSelectItems(IntPtr folder,uint count,[In]IntPtr[] ids,uint flags);
 public static void Reveal(string path){
  IntPtr folder=IntPtr.Zero,item=IntPtr.Zero;
  try{
   Marshal.ThrowExceptionForHR(SHParseDisplayName(Path.GetDirectoryName(path),IntPtr.Zero,out folder,0,IntPtr.Zero));
   Marshal.ThrowExceptionForHR(SHParseDisplayName(path,IntPtr.Zero,out item,0,IntPtr.Zero));
   Marshal.ThrowExceptionForHR(SHOpenFolderAndSelectItems(folder,1,new IntPtr[]{ILFindLastID(item)},0));
  }finally{Marshal.FreeCoTaskMem(folder);Marshal.FreeCoTaskMem(item);}
 }
 public static BitmapSource Decode(string path,int width){
  using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete)){
   var img=new BitmapImage();img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;
   if(width>0)img.DecodePixelWidth=width;img.StreamSource=f;img.EndInit();img.Freeze();return img;
  }
 }
 public static BitmapSource Thumb(Entry file){
  IntPtr bmp=IntPtr.Zero;IFactory factory=null;Guid iid=typeof(IFactory).GUID;
  try{
   if(SHCreateItemFromParsingName(file.Path,IntPtr.Zero,ref iid,out factory)>=0&&factory.GetImage(new Size2{X=400,Y=400},8,out bmp)>=0&&bmp!=IntPtr.Zero){
    var image=Imaging.CreateBitmapSourceFromHBitmap(bmp,IntPtr.Zero,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
    image.Freeze();return image;
   }
  }catch(COMException){}
  finally{if(bmp!=IntPtr.Zero)DeleteObject(bmp);if(factory!=null)Marshal.ReleaseComObject(factory);}
  if(file.Kind==1)return Decode(file.Path,360);
  return null;
 }
 public static void Drag(UIElement origin,Entry file){
  var data=new DataObject();data.SetData(DataFormats.FileDrop,new string[]{file.Path});
  DragDrop.DoDragDrop(origin,data,DragDropEffects.Copy);
 }
}
