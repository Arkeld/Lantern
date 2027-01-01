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
  Exec("create table if not exists prompts(folder text,name text,stamp integer,bytes integer,body text,primary key(folder,name)) without rowid");
  // Only derived prompts are invalidated when extraction changes.
  Exec("begin immediate");
  try{
   IntPtr version=Query("pragma user_version");
   int current=Row(version)?(int)sqlite3_column_int64(version,0):0;
   sqlite3_reset(version);
   if(current<2){Exec("delete from prompts");Exec("pragma user_version=2");}
   // Retry empty results once using cached metadata. Preserve successful extractions.
   if(current<3){if(current>=2)Exec("delete from prompts where body=''");Exec("pragma user_version=3");}
   Exec("commit");
  }catch{Exec("rollback");throw;}
  Exec("create index if not exists byname on files(folder,lowername)");
  Exec("create index if not exists bytime on files(folder,stamp)");
 }
 public string IndexedPrompt(Entry item){
  IntPtr s=Query("select body from prompts where folder=? and name=? and stamp=? and bytes=?",Path.GetDirectoryName(item.Path),item.Name,item.Stamp,item.Size);
  try{return Row(s)?Text(s,0):null;}finally{sqlite3_reset(s);}
 }
 public static bool CanDescend(DirectoryInfo dir,string home){
  return (dir.Attributes&FileAttributes.ReparsePoint)==0&&!dir.FullName.Equals(home,StringComparison.OrdinalIgnoreCase);
 }
 public static List<string> Folders(string root,bool deep,string home,CancellationToken cancel,out int skipped){
  skipped=0;var paths=new List<string>{root};
  if(deep)for(int i=0;i<paths.Count;i++){
   cancel.ThrowIfCancellationRequested();
   try{
    foreach(var child in new DirectoryInfo(paths[i]).EnumerateDirectories()){
     cancel.ThrowIfCancellationRequested();
     if(CanDescend(child,home))paths.Add(child.FullName);
    }
   }catch(IOException){skipped++;}catch(UnauthorizedAccessException){skipped++;}
  }
  return paths;
 }
 public void CancelScan(){try{Exec("rollback");}catch(IOException){}}
 public void Scan(string folder,CancellationToken cancel,Action<string> progress){
  var pulse=System.Diagnostics.Stopwatch.StartNew();
  progress("Reading saved index…");
  var old=new Dictionary<string,long[]>(StringComparer.Ordinal);
  IntPtr s=Query("select f.name,f.stamp,f.bytes,p.name is not null from files f left join prompts p using(folder,name,stamp,bytes) where f.folder=?",folder);
  while(Row(s)){cancel.ThrowIfCancellationRequested();
   if(pulse.ElapsedMilliseconds>=150){progress("Reading index   ·   "+old.Count.ToString("N0")+" entries");pulse.Restart();}
   old[Text(s,0)]=new long[]{sqlite3_column_int64(s,1),sqlite3_column_int64(s,2),sqlite3_column_int64(s,3)};}
  progress("Checking folder…");pulse.Restart();
  int seen=0,read=0,failed=0,built=0;bool write=false;
  foreach(FileInfo info in new DirectoryInfo(folder).EnumerateFiles()){
   cancel.ThrowIfCancellationRequested();
   int type=Entry.TypeOf(info.Name);if(type==0)continue;
   long[] prior;old.TryGetValue(info.Name,out prior);old.Remove(info.Name);
   seen++;
   try{
    long stamp=info.LastWriteTimeUtc.Ticks,len=info.Length;
    bool changed=prior==null||prior[0]!=stamp||prior[1]!=len;
    if(changed||prior[2]==0){
     string tags;
     if(changed)tags=Metadata.Read(info.FullName).ToLowerInvariant();
     else{
      IntPtr cached=Query("select tags from files where folder=? and name=?",folder,info.Name);
      try{if(!Row(cached))continue;tags=Text(cached,0);}finally{sqlite3_reset(cached);}
     }
     string body=PromptText.Extract(tags);
     if(!write){Exec("begin immediate");write=true;}
     if(changed)Exec("insert or replace into files values(?,?,?,?,?,?,?)",folder,info.Name,stamp,len,type,info.Name.ToLowerInvariant(),tags);
     Exec("insert or replace into prompts values(?,?,?,?,?)",folder,info.Name,stamp,len,body);
     if(changed)read++;else built++;
     if((read+built)%64==0){Exec("commit");write=false;}
    }
   }catch(UnauthorizedAccessException){failed++;}catch(IOException ex){if(ex.Message.StartsWith("Index:"))throw;failed++;}
   if(pulse.ElapsedMilliseconds>=150){
    progress((built>0?"Preparing prompts   ·   ":"")+seen.ToString("N0")+" checked   ·   "+(seen-read-failed).ToString("N0")+" reused   ·   "+read.ToString("N0")+" indexed");
    pulse.Restart();
   }
  }
  cancel.ThrowIfCancellationRequested();
  if(old.Count>0)progress("Removing "+old.Count.ToString("N0")+" missing entries from index…");
  if(!write)Exec("begin immediate");
  foreach(string name in old.Keys){
   Exec("delete from files where folder=? and name=?",folder,name);
   Exec("delete from prompts where folder=? and name=?",folder,name);
  }
  Exec("commit");
  progress("Ready   ·   "+(seen-read-failed).ToString("N0")+" reused   ·   "+read.ToString("N0")+" indexed"+(failed>0?"   ·   "+failed+" unavailable":""));
 }
 public List<Entry> Find(string folder,string input,int type,int scope,int order,CancellationToken cancel,List<string> paths=null){
  var args=new List<object>();
  var exact=new List<Regex>();
  string sql="select name,stamp,bytes,kind,folder from ";
  sql+=scope==3&&!String.IsNullOrWhiteSpace(input)?"prompts join files using(folder,name,stamp,bytes)":"files";
  if(paths==null){sql+=" where folder=?";args.Add(folder);}
  else{
   Exec("create temp table if not exists selected(folder text primary key) without rowid");
   Exec("delete from selected");
   foreach(string path in paths){cancel.ThrowIfCancellationRequested();Exec("insert or ignore into selected values(?)",path);}
   sql+=" where folder in (select folder from selected)";
  }
  if(type!=0){sql+=" and kind=?";args.Add(type);}
  foreach(Match m in Regex.Matches(input.ToLowerInvariant(),"\"([^\"]+)\"|[^\\s\"]+")){
   string t=m.Value.Trim('"');if(t.Length==0)continue;
   if(m.Groups[1].Success){
    const string word=@"[\p{L}\p{M}\p{N}]";
    exact.Add(new Regex((Regex.IsMatch(t,"^"+word)?"(?<!"+word+")":"")+Regex.Escape(t)+(Regex.IsMatch(t,word+"$")?"(?!"+word+")":"")));
   }
   if(args.Count>120)throw new Exception("Please use fewer search terms.");
   if(scope==0){sql+=" and (instr(lowername,?)>0 or instr(tags,?)>0)";args.Add(t);}
   else if(scope==3)sql+=" and instr(body,?)>0";
   else sql+=scope==1?" and instr(tags,?)>0":" and instr(lowername,?)>0";
   args.Add(t);
  }
  // SQLite filters substrings first. Only load candidate text for quoted terms.
  if(exact.Count>0)sql=sql.Replace("kind,folder from","kind,folder,"+new[]{"lowername,tags","tags","lowername","body"}[scope]+" from");
  sql+=" order by "+new[]{"lowername","lowername desc","stamp desc","stamp"}[order];
  var list=new List<Entry>();IntPtr s=Query(sql,args.ToArray());
  while(Row(s)){
   cancel.ThrowIfCancellationRequested();
   if(exact.Count>0){
    string first=Text(s,5),second=null;
    bool match=true;
    foreach(var term in exact){
     if(term.IsMatch(first))continue;
     if(scope==0&&term.IsMatch(second??(second=Text(s,6))))continue;
     match=false;break;
    }
    if(!match)continue;
   }
   list.Add(new Entry(Text(s,4),Text(s,0),sqlite3_column_int64(s,1),sqlite3_column_int64(s,2),(int)sqlite3_column_int64(s,3)));}
  return list;
 }
 public void Dispose(){foreach(IntPtr s in statements.Values)sqlite3_finalize(s);sqlite3_close(db);}
}
