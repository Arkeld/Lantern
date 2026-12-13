using System;
using System.IO;
using System.Threading;
using System.Windows;
static class Checks {
 public static int Run(){
  string report=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Test-results.txt");
  string dir=Path.Combine(Path.GetTempPath(),"Lantern-"+Guid.NewGuid().ToString("N"));
  try{
   Directory.CreateDirectory(dir);
   string file=Path.Combine(dir,"Moon #1 日本.png");
   File.WriteAllBytes(file,Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAABAAAAAQCAIAAACQkWg2AAAAP3pUWHR3b3JrZmxvdwAAeJyrVsrLT0ktVrJSiK5WykwB0obmOgpKJakVJUC2UoxSbbVSbSxQJCczLxusLLYWAJV5D19RwNQZAAAAEElEQVR4nGNgGAWjYBTAAAADEAABPywr7AAAAABJRU5ErkJggg=="));
   string wf=Metadata.Workflow(Metadata.Read(file));
   if(wf==null||!wf.Contains("17"))throw new Exception("Workflow extraction failed.");
   if(Preview.Decode(file,0).PixelWidth<1)throw new Exception("PNG decode failed.");
   File.WriteAllBytes(Path.Combine(dir,"other.png"),Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAABAAAAAQCAIAAACQkWg2AAAAH3pUWHRwcm9tcHQAAHicq1YqTk1NUbIyNDI2MTWrBQAkzgRNeW+AUQAAACFpVFh0d29ya2Zsb3cAAQAAAHicK0pNUcjNz89TeLpkDgAfBwVa7H+MNwAAABlJREFUeJxjZGD4z0AKYCJJ9aiGUQ1DSgMAPjABH1olvcoAAAAASUVORK5CYII="));
   if(Entry.TypeOf("test.flac")!=3||Entry.TypeOf("test.mp4")!=2)throw new Exception("Media filters failed.");
   using(var db=new Database(Path.Combine(dir,"test.db"))){
    db.Init();string progress="";Action<string> note=delegate(string s){progress=s;};
    db.Scan(dir,CancellationToken.None,note);
    if(db.Find(dir,"moon nodes",1,0,0,CancellationToken.None).Count!=1)throw new Exception("Mixed search failed.");
    if(db.Find(dir,"\"red moon\" 夜 123456",1,1,1,CancellationToken.None).Count!=1)throw new Exception("Metadata search failed.");
    db.Scan(dir,CancellationToken.None,note);
    if(!progress.Contains("2 reused"))throw new Exception("Cache check failed.");
    File.Delete(file);db.Scan(dir,CancellationToken.None,note);
    if(db.Find(dir,"",0,0,2,CancellationToken.None).Count!=1)throw new Exception("Delete detection failed.");
   }
   File.WriteAllText(report,"Passed: PNG decoding, compressed metadata, workflow extraction, SQLite, search, Unicode, cache reuse, deletion detection and media type checks.");
   return 0;
  }catch(Exception ex){try{File.WriteAllText(report,ex.ToString());}catch{}if(Environment.GetEnvironmentVariable("CI")!="true")MessageBox.Show(ex.ToString(),"Lantern checks");return 1;}
  finally{try{Directory.Delete(dir,true);}catch{}}
 }
}
