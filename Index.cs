using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

sealed class Entry {
 public string Path, Name;
 public long Stamp, Size;
 public int Kind;
 public Entry(string folder,string name,long stamp,long size,int kind){
  Name=name; Path=System.IO.Path.Combine(folder,name); Stamp=stamp; Size=size; Kind=kind;
 }
 public static int TypeOf(string path){
  string ext=System.IO.Path.GetExtension(path).ToLowerInvariant();
  if(ext.Length<2)return 0;
  string k="|"+ext.Substring(1)+"|";
  if("|png|jpg|jpeg|jfif|webp|gif|avif|bmp|tif|tiff|heic|".Contains(k))return 1;
  if("|mp4|webm|mov|mkv|m4v|avi|wmv|mpg|mpeg|ogv|m2ts|".Contains(k))return 2;
  if("|mp3|wav|flac|ogg|opus|m4a|aac|oga|wma|aif|aiff|weba|".Contains(k))return 3;
  return 0;
 }
}
sealed class Database:IDisposable {
 const string Lib="winsqlite3.dll";
 const CallingConvention CC=CallingConvention.Cdecl;
 [DllImport(Lib,CallingConvention=CC,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int sqlite3_open16(string path,out IntPtr db);
 [DllImport(Lib,CallingConvention=CC,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int sqlite3_prepare16_v2(IntPtr db,string sql,int bytes,out IntPtr stmt,IntPtr tail);
 [DllImport(Lib,CallingConvention=CC,CharSet=CharSet.Unicode,ExactSpelling=true)] static extern int sqlite3_bind_text16(IntPtr s,int i,string value,int n,IntPtr destructor);
 [DllImport(Lib,CallingConvention=CC)] static extern int sqlite3_bind_int64(IntPtr s,int i,long v);
 [DllImport(Lib,CallingConvention=CC)] static extern int sqlite3_step(IntPtr s);
 [DllImport(Lib,CallingConvention=CC)] static extern int sqlite3_reset(IntPtr s);
 [DllImport(Lib,CallingConvention=CC)] static extern int sqlite3_finalize(IntPtr s);
 [DllImport(Lib,CallingConvention=CC)] static extern long sqlite3_column_int64(IntPtr s,int i);
 [DllImport(Lib,CallingConvention=CC)] static extern IntPtr sqlite3_column_text16(IntPtr s,int i);
 [DllImport(Lib,CallingConvention=CC)] static extern IntPtr sqlite3_errmsg16(IntPtr db);
 [DllImport(Lib,CallingConvention=CC)] static extern int sqlite3_busy_timeout(IntPtr db,int ms);
 [DllImport(Lib,CallingConvention=CC)] static extern int sqlite3_close(IntPtr db);
 IntPtr db;
 Dictionary<string,IntPtr> statements=new Dictionary<string,IntPtr>();
 public Database(string file){
  Check(sqlite3_open16(file,out db));sqlite3_busy_timeout(db,5000);
 }
 void Check(int rc){if(rc!=0)throw new IOException("Index: "+(db==IntPtr.Zero?"Cannot open database":Marshal.PtrToStringUni(sqlite3_errmsg16(db))));}
 IntPtr Query(string sql,params object[] args){
  IntPtr s;
  if(!statements.TryGetValue(sql,out s)){Check(sqlite3_prepare16_v2(db,sql,-1,out s,IntPtr.Zero));statements.Add(sql,s);}
  sqlite3_reset(s);
  for(int j=0;j<args.Length;j++){
   string t=args[j] as string;
   Check(t==null?sqlite3_bind_int64(s,j+1,Convert.ToInt64(args[j])):sqlite3_bind_text16(s,j+1,t,t.Length*2,new IntPtr(-1)));
  }
  return s;
 }
 bool Row(IntPtr s){int rc=sqlite3_step(s);if(rc==100)return true;if(rc!=101)Check(rc);return false;}
 void Exec(string sql,params object[] args){IntPtr s=Query(sql,args);while(Row(s)){}}
 static string Text(IntPtr s,int i){return Marshal.PtrToStringUni(sqlite3_column_text16(s,i))??"";}
 public void Init(){
  Exec("pragma journal_mode=WAL");Exec("pragma synchronous=NORMAL");
  Exec("create table if not exists files(folder text,name text,stamp integer,bytes integer,kind integer,lowername text,tags text,primary key(folder,name)) without rowid");
  Exec("create index if not exists byname on files(folder,lowername)");
  Exec("create index if not exists bytime on files(folder,stamp)");
 }
 public void Scan(string folder,CancellationToken cancel,Action<string> progress){
  var pulse=System.Diagnostics.Stopwatch.StartNew();
  progress("Reading saved index…");
  var old=new Dictionary<string,long[]>(StringComparer.Ordinal);
  IntPtr s=Query("select name,stamp,bytes from files where folder=?",folder);
  while(Row(s)){cancel.ThrowIfCancellationRequested();
   if(pulse.ElapsedMilliseconds>=150){progress("Reading index   ·   "+old.Count.ToString("N0")+" entries");pulse.Restart();}
   old[Text(s,0)]=new long[]{sqlite3_column_int64(s,1),sqlite3_column_int64(s,2)};}
  progress("Checking folder…");pulse.Restart();
  int seen=0,read=0,failed=0;bool write=false;
  foreach(FileInfo info in new DirectoryInfo(folder).EnumerateFiles()){
   cancel.ThrowIfCancellationRequested();
   int type=Entry.TypeOf(info.Name);if(type==0)continue;
   long[] prior;old.TryGetValue(info.Name,out prior);old.Remove(info.Name);
   seen++;
   try{
    long stamp=info.LastWriteTimeUtc.Ticks,len=info.Length;
    if(prior==null||prior[0]!=stamp||prior[1]!=len){
     string tags=Metadata.Read(info.FullName).ToLowerInvariant();
     if(!write){Exec("begin immediate");write=true;}
     Exec("insert or replace into files values(?,?,?,?,?,?,?)",folder,info.Name,stamp,len,type,info.Name.ToLowerInvariant(),tags);
     read++;
     if(read%64==0){Exec("commit");write=false;}
    }
   }catch(UnauthorizedAccessException){failed++;}catch(IOException ex){if(ex.Message.StartsWith("Index:"))throw;failed++;}
   if(pulse.ElapsedMilliseconds>=150){
    progress(seen.ToString("N0")+" checked   ·   "+(seen-read-failed).ToString("N0")+" reused   ·   "+read.ToString("N0")+" indexed");
    pulse.Restart();
   }
  }
  cancel.ThrowIfCancellationRequested();
  if(old.Count>0)progress("Removing "+old.Count.ToString("N0")+" missing entries from index…");
  if(!write)Exec("begin immediate");
  foreach(string name in old.Keys)Exec("delete from files where folder=? and name=?",folder,name);
  Exec("commit");
  progress("Ready   ·   "+(seen-read-failed).ToString("N0")+" reused   ·   "+read.ToString("N0")+" indexed"+(failed>0?"   ·   "+failed+" unavailable":""));
 }
 public List<Entry> Find(string folder,string input,int type,int scope,int order,CancellationToken cancel){
  var args=new List<object>{folder};
  string sql="select name,stamp,bytes,kind from files where folder=?";
  if(type!=0){sql+=" and kind=?";args.Add(type);}
  foreach(Match m in Regex.Matches(input.ToLowerInvariant(),"\"([^\"]+)\"|[^\\s\"]+")){
   string t=m.Value.Trim('"');if(t.Length==0)continue;
   if(args.Count>120)throw new Exception("Please use fewer search terms.");
   if(scope==0){sql+=" and (instr(lowername,?)>0 or instr(tags,?)>0)";args.Add(t);}
   else sql+=scope==1?" and instr(tags,?)>0":" and instr(lowername,?)>0";
   args.Add(t);
  }
  sql+=" order by "+new[]{"lowername","lowername desc","stamp desc","stamp"}[order];
  var list=new List<Entry>();IntPtr s=Query(sql,args.ToArray());
  while(Row(s)){cancel.ThrowIfCancellationRequested();list.Add(new Entry(folder,Text(s,0),sqlite3_column_int64(s,1),sqlite3_column_int64(s,2),(int)sqlite3_column_int64(s,3)));}
  return list;
 }
 public void Dispose(){foreach(IntPtr s in statements.Values)sqlite3_finalize(s);sqlite3_close(db);}
}
