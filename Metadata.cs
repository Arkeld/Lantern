using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Collections.Generic;

static class Metadata {
 const int Cap=2097152;
 static int Big(byte[] b,int i){return (b[i]<<24)|(b[i+1]<<16)|(b[i+2]<<8)|b[i+3];}
 static string A(byte[] b,int i,int n){return Encoding.ASCII.GetString(b,i,n);}
 static string Decode(byte[] b,int i,int n){
  try{return new UTF8Encoding(false,true).GetString(b,i,n);}
  catch(DecoderFallbackException){return Encoding.GetEncoding(1252).GetString(b,i,n);}
 }
 static byte[] Inflate(byte[] b,int start){
  using(var stream=new MemoryStream(b,start+2,b.Length-start-2))
  using(var zip=new DeflateStream(stream,CompressionMode.Decompress))
  using(var dst=new MemoryStream()){
   byte[] block=new byte[8192];int n;
   while((n=zip.Read(block,0,block.Length))>0){if(dst.Length+n>Cap)throw new InvalidDataException();dst.Write(block,0,n);}
   return dst.ToArray();
  }
 }
 static void Png(BinaryReader r,StringBuilder output){
  Stream f=r.BaseStream;f.Position=8;
  for(int j=0;j<4096&&f.Position+12<=f.Length&&output.Length<Cap;j++){
   int n=Big(r.ReadBytes(4),0);string k=A(r.ReadBytes(4),0,4);
   long end=f.Position+n+4;if(n<0||end>f.Length||k=="IEND")break;
   if(k=="eXIf"&&n<=Cap)Strings(r.ReadBytes(n),output);
   if(k=="tEXt"||k=="zTXt"||k=="iTXt"){
    if(n>Cap){output.AppendLine("[Oversize tag omitted]");f.Position=end;continue;}
    byte[] b=r.ReadBytes(n);int z=Array.IndexOf(b,(byte)0);
    if(z>0&&z<n-1){
     string key=A(b,0,z);int pos=z+1;
     bool compressed=k=="zTXt"||(k=="iTXt"&&b[pos]==1);
     if(k=="zTXt")pos++;
     if(k=="iTXt"){
      pos+=2;
      for(int a=0;a<2;a++){if(pos>=n)break;int next=Array.IndexOf(b,(byte)0,pos);pos=next<0?n:next+1;}
     }
     if(pos<n){
      if(compressed){b=Inflate(b,pos);pos=0;}
      output.AppendLine(key).AppendLine(Decode(b,pos,b.Length-pos)).AppendLine();
     }
    }
   }
   f.Position=end;
  }
 }
 static void Strings(byte[] b,StringBuilder sb){
  // Read printable runs inside metadata blocks only. Keep UTF-16 comments separately.
  int a=0;
  for(int i=0;i<=b.Length&&sb.Length<Cap;i++){
   if(i+8<=b.Length&&b[i]==85&&A(b,i,8)=="UNICODE\0"){
    int p=i+8;if(p+2<=b.Length){
     var enc=b[p]==0||b[p]==254?Encoding.BigEndianUnicode:Encoding.Unicode;
     sb.AppendLine(enc.GetString(b,p,b.Length-p).Trim('\0',(char)0xFEFF));return;
    }
   }
   if(i<b.Length&&(b[i]>=32||b[i]==10||b[i]==13||b[i]==9))continue;
   if(i-a>=3)sb.AppendLine(Decode(b,a,i-a));a=i+1;
  }
 }
 // Mark only the movie-level user data as free in a private playback copy.
 // Keeping every box the same length preserves all track offsets.
 static long UserData(BinaryReader r,long end,bool movie){
  var f=r.BaseStream;
  for(int i=0;i<4096&&end-f.Position>=8;i++){
   long start=f.Position,size=(uint)Big(r.ReadBytes(4),0);
   string type=A(r.ReadBytes(4),0,4);
   if(size==1){if(end-f.Position<8)return -1;size=((long)Big(r.ReadBytes(4),0)<<32)+(uint)Big(r.ReadBytes(4),0);}
   if(size==0)size=end-start;
   if(size<f.Position-start||size>end-start)return -1;
   if(movie&&type=="udta")return start+4;
   if(!movie&&type=="moov")return UserData(r,start+size,true);
   f.Position=start+size;
  }
  return -1;
 }
 public static string PlaybackCopy(string path,string home,System.Threading.CancellationToken token){
  if(!Path.GetExtension(path).Equals(".mp4",StringComparison.OrdinalIgnoreCase))return null;
  using(var f=File.OpenRead(path))using(var reader=new BinaryReader(f)){
   if(f.Length>536870912)return null;
   long offset=UserData(reader,f.Length,false);
   if(offset<0)return null;
   string copy=Path.Combine(home,"Preview-"+Guid.NewGuid().ToString("N")+".mp4");
   var output=new FileStream(copy,FileMode.CreateNew,FileAccess.Write,FileShare.None);
   try{
    using(output){
     f.Position=0;byte[] block=new byte[131072];int n;
     while((n=f.Read(block,0,block.Length))>0){token.ThrowIfCancellationRequested();output.Write(block,0,n);}
     output.Position=offset;output.Write(Encoding.ASCII.GetBytes("free"),0,4);
    }
    return copy;
   }catch{File.Delete(copy);throw;}
  }
 }
 static void Mp4(BinaryReader r,long end,int depth,StringBuilder sb){
  Stream f=r.BaseStream;if(depth>7)return;
  for(int j=0;j<4096&&f.Position+8<=end&&sb.Length<Cap;j++){
   long p=f.Position,n=(uint)Big(r.ReadBytes(4),0);string t=A(r.ReadBytes(4),0,4);
   if(n==1){byte[] b=r.ReadBytes(8);if(b.Length!=8)return;n=((long)Big(b,0)<<32)+(uint)Big(b,4);}
   if(n< f.Position-p||n>end-p)return;
   if(t=="meta")f.Position+=4;
   if(t=="moov"||t=="udta"||t=="meta")Mp4(r,p+n,depth+1,sb);
   else if(t=="ilst"||t=="keys"||t=="uuid"){
    int count=(int)Math.Min(Cap,p+n-f.Position);
    Strings(r.ReadBytes(count),sb);
   }
   f.Position=p+n;
  }
 }
 static void Other(BinaryReader r,string ext,StringBuilder sb){
  Stream f=r.BaseStream;long len=f.Length;
  if(len<12)return;
  byte[] h=r.ReadBytes(12);string sig=A(h,0,4);
  if(sig=="RIFF"){
   while(f.Position+8<=len&&sb.Length<Cap){
    string key=A(r.ReadBytes(4),0,4);long n=r.ReadUInt32(),end=f.Position+n+n%2;
    if(n<=Cap&&("|LIST|ID3 |id3 |EXIF|XMP |").Contains("|"+key+"|"))Strings(r.ReadBytes((int)n),sb);
    f.Position=end;
   }
  }else if(h[0]==255&&h[1]==216){
   f.Position=2;
   while(f.Position+4<=len&&r.ReadByte()==255&&sb.Length<Cap){
    int tag=r.ReadByte();if(tag==218||tag==217)break;
    int n=r.ReadByte()*256+r.ReadByte()-2;if(n<0)break;
    if(tag==225||tag==254)Strings(r.ReadBytes(n),sb);else f.Position+=n;
   }
  }else if(sig=="fLaC"){
   f.Position=4;
   while(f.Position+4<=len&&sb.Length<Cap){
    int code=Big(r.ReadBytes(4),0),n=code&0xffffff;
    if(((code>>24)&127)==4&&n<=Cap)Strings(r.ReadBytes(n),sb);else f.Position+=n;
    if(code<0)break;
   }
  }else if(sig.StartsWith("ID3")){
   int n=(h[6]<<21)|(h[7]<<14)|(h[8]<<7)|h[9];f.Position=10;
   Strings(r.ReadBytes(Math.Min(n,Cap)),sb);
  }else if(ext==".mp4"||ext==".m4a"||ext==".mov"||ext==".m4v"){
   f.Position=0;Mp4(r,len,0,sb);
  }else if(sig=="OggS"||ext==".webm"||ext==".mkv"){
   f.Position=0;byte[] b=r.ReadBytes(262144);
   if(sig=="OggS"){
    int p=0;for(int page=0;page<2&&p+27<b.Length;page++){
     int l=b[p+26],size=0;if(p+27+l>b.Length)break;
     for(int i=0;i<l;i++)size+=b[p+27+i];p+=27+l;
     Strings(new ArraySegment<byte>(b,p,Math.Min(size,b.Length-p)).ToArrayCompat(),sb);p+=size;
    }
   }else{
    for(int i=0;i+4<b.Length;i++){
     if(Big(b,i)==0x1f43b675)break;
     if(b[i]!=0x44||b[i+1]!=0x87)continue;
     int pos=i+2,mask=128;while(mask>0&&(b[pos]&mask)==0)mask>>=1;
     if(mask<16)continue;
     int n=b[pos++]&(mask-1);
     while(mask<128&&pos<b.Length){n=n*256+b[pos++];mask*=2;}
     if(n>0&&pos+n<=b.Length){sb.AppendLine(Decode(b,pos,n));i=pos+n-1;}
    }
   }
  }
 }
 static byte[] ToArrayCompat(this ArraySegment<byte> s){byte[] b=new byte[s.Count];Buffer.BlockCopy(s.Array,s.Offset,b,0,s.Count);return b;}
 public static string Read(string path){
  var sb=new StringBuilder();
  using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
  using(var r=new BinaryReader(f)){
   try{
    if(f.Length>=8&&Big(r.ReadBytes(4),0)==unchecked((int)0x89504E47))Png(r,sb);
    else{f.Position=0;Other(r,Path.GetExtension(path).ToLowerInvariant(),sb);}
   }catch(InvalidDataException){sb.AppendLine("[Invalid compressed metadata]");}
    catch(EndOfStreamException){}catch(ArgumentException){}catch(IndexOutOfRangeException){}
  }
  return sb.ToString(0,Math.Min(Cap,sb.Length)).Replace('\0',' ');
 }
 public static string Workflow(string text){
  var json=new JavaScriptSerializer{MaxJsonLength=Cap,RecursionLimit=100};
  foreach(Match m in Regex.Matches(text,"(?i)workflow[\"'\\s:=]*\\{")){
   int start=m.Index+m.Length-1,depth=0;bool quoted=false;
   for(int i=start;i<text.Length;i++){
    char c=text[i];if(quoted&&c=='\\'){i++;continue;}
    if(c=='"')quoted=!quoted;
    if(quoted)continue;
    if(c=='{')depth++;
    if(c=='}'&&--depth==0){
     string v=text.Substring(start,i-start+1);
     try{var obj=json.DeserializeObject(v) as Dictionary<string,object>;if(obj!=null&&obj.ContainsKey("nodes")&&obj["nodes"] is object[])return v;}catch(Exception){}
     break;
    }
   }
  }
  return null;
 }
}

// Searchable prompt text is kept separate from the complete metadata.
// A graph link is followed only through text and conditioning inputs.
static class PromptText {
 const int Limit=2097152;
 static readonly Regex Header=new Regex(@"(?im)^(prompt|parameters|workflow)[ \t]*(?:[:=][ \t]*|\r?\n)");
 static readonly Regex Stop=new Regex(@"(?im)^\s*(?:negative prompt:|steps:\s*\d|sampler:|cfg scale:|seed:\s*\d)");
 static readonly Regex Keys=new Regex(@"^(?:text|string|prompt|positive|positive_prompt|positive_text|prompt_text|text_positive|input_text|input_string|text_input|prompt_input|prompt_positive|text_prompt|textline|multiline_text|text_multiline|text_box|clip_[gl]|t5xxl|t5|caption|lyrics|tags|instruction|wildcard_text|populated_text|text_[gl]|text_t5xxl|text_clip_[lg]|value|input)(?:_?[a-z]|_?[0-9]+)?$");
 static readonly Regex Links=new Regex(@"^(?:conditioning|cond|guidance|source|positive_conditioning|conditioning_to|conditioning_from|conditioning_positive|positive_cond|conditioning_base|base_conditioning|conditioning_add)(?:_?[a-z]|_?[0-9]+)?$");
 static string Key(string name){return name.Trim().ToLowerInvariant().Replace(' ','_').Replace('-','_');}
 static bool TextKey(string name){return Keys.IsMatch(Key(name));}
 static bool PositiveKey(string k){
  return k=="positive"||k=="positive_prompt"||k=="positive_conditioning"||k=="positive_text"||k=="text_positive"||k=="conditioning_positive"||k=="positive_cond"||k=="prompt_positive";
 }
 static object Get(Dictionary<string,object> d,string name){
  object v;return d!=null&&d.TryGetValue(name,out v)?v:null;
 }
 static string Lower(object o){return (o as string??"").ToLowerInvariant();}
 static bool Encoder(string type){return type.Contains("textencode")||type.Contains("text_encode")||type.Contains("encodeprompt")||type.Contains("encodetext")||type.Contains("textencoder")||type.Contains("clipencode")||type.Contains("groundedencode");}
 static bool Negative(Dictionary<string,object> node){
  return Lower(Get(Get(node,"_meta") as Dictionary<string,object>,"title")??Get(node,"title")).Contains("negative");
 }
 sealed class Graph {
  public Dictionary<string,object> nodes;
  public HashSet<string> visited=new HashSet<string>();
  public List<string> parts=new List<string>();
  int total=0;
  HashSet<string> unique=new HashSet<string>();
  public bool rooted;
  public void Add(object x){
   string s=x as string;
   if(String.IsNullOrWhiteSpace(s)||total>=Limit||!unique.Add(s.Trim()))return;
   parts.Add(s.Trim());total+=s.Length;
  }
  public void Follow(object input,int depth){
   object[] link=input as object[];
   if(link==null){Add(input);return;}
   if(link.Length!=2||depth>48)return;
   string id=Convert.ToString(link[0]);
   if(!visited.Add(id))return;
   var node=Get(nodes,id) as Dictionary<string,object>;
   var fields=Get(node,"inputs") as Dictionary<string,object>;
   if(fields==null)return;
   if(Lower(Get(node,"class_type"))=="comfyswitchnode"){
    object flag=Get(fields,"switch");
    var control=flag as object[];
    if(control!=null&&control.Length==2){
     var source=Get(nodes,Convert.ToString(control[0])) as Dictionary<string,object>;
     if(Lower(Get(source,"class_type"))=="primitiveboolean")
      flag=Get(Get(source,"inputs") as Dictionary<string,object>,"value");
    }
    // Never mix inactive text into the positive prompt.
    if(flag is bool)Follow(Get(fields,(bool)flag?"on_true":"on_false"),depth+1);
    return;
   }
   foreach(var pair in fields){
    string k=Key(pair.Key);
    if(k.Contains("negative"))continue;
    if(TextKey(k)||(Links.IsMatch(k)&&pair.Value is object[]))Follow(pair.Value,depth+1);
   }
  }
  public void Api(Dictionary<string,object> data){
   nodes=data;visited.Clear();
   var fallback=new List<string>();bool positive=false;var excluded=new Graph{nodes=data};
   foreach(var pair in data){
    var node=pair.Value as Dictionary<string,object>;
    var fields=Get(node,"inputs") as Dictionary<string,object>;
    if(fields==null)continue;
    string type=Lower(Get(node,"class_type"));
    if(type=="basicguider"&&fields.ContainsKey("conditioning")){positive=true;Follow(fields["conditioning"],0);}
    foreach(var field in fields){
     string k=Key(field.Key);
     if(k=="negative"||k=="negative_conditioning"||k=="negative_prompt")excluded.Follow(field.Value,0);
     if(PositiveKey(k)){
      positive=true;Follow(field.Value,0);
     }
    }
    if(!Negative(node)&&(Encoder(type)||fields.ContainsKey("prompt")||fields.ContainsKey("lyrics")))fallback.Add(pair.Key);
   }
   rooted=positive;
   if(!positive)foreach(string id in fallback)if(!excluded.visited.Contains(id))Follow(new object[]{id,0},0);
  }
  // Convert the visual graph into the same named input links as the API graph.
  // Never search titles, node properties or arbitrary widget arrays.
  public void Workflow(object[] list,object[] edges){
   var sources=new Dictionary<string,object[]>();
   if(edges!=null)foreach(object e in edges){
    var edge=e as object[];var named=e as Dictionary<string,object>;
    if(edge!=null&&edge.Length>=3)sources[Convert.ToString(edge[0])]=new object[]{edge[1],edge[2]};
    else if(named!=null&&Get(named,"origin_id")!=null)sources[Convert.ToString(Get(named,"id"))]=new object[]{Get(named,"origin_id"),Get(named,"origin_slot")};
   }
   var api=new Dictionary<string,object>();
   foreach(object o in list){
    var node=o as Dictionary<string,object>;
    if(node==null||Get(node,"id")==null)continue;
    string type=Lower(Get(node,"type"));
    var fields=new Dictionary<string,object>();
    var inputs=Get(node,"inputs") as object[];
    var widgets=Get(node,"widgets_values") as object[];
    int slot=0;
    if(inputs!=null)foreach(object f in inputs){
     var field=f as Dictionary<string,object>;
     string k=Lower(Get(field,"name"));
     object[] link;
     if(Get(field,"link")!=null&&sources.TryGetValue(Convert.ToString(Get(field,"link")),out link))fields[k]=link;
     else if(Get(field,"widget")!=null&&widgets!=null&&slot<widgets.Length&&(TextKey(k)||k=="switch"))fields[k]=widgets[slot];
     if(Get(field,"widget")!=null)slot++;
    }
    var byName=Get(node,"widgets_values_named") as Dictionary<string,object> ?? Get(node,"widgets_values") as Dictionary<string,object>;
    if(byName!=null)foreach(var pair in byName)if((TextKey(pair.Key)||pair.Key=="switch")&&!fields.ContainsKey(pair.Key))fields[pair.Key]=pair.Value;
    if(type=="primitiveboolean"&&widgets!=null&&widgets.Length>0&&!fields.ContainsKey("value"))fields["value"]=widgets[0];
    bool provider=type.Contains("primitive")||type.Contains("multiline")||type.Contains("string")||type.Contains("text")||type.Contains("prompt");
    if(widgets!=null&&slot==0&&(Encoder(type)||provider)){
     bool connected=false;
     foreach(string k in fields.Keys)if(TextKey(k))connected=true;
     if(!connected)for(int j=0;j<widgets.Length;j++){
      if(widgets[j] is string){
       fields["text_"+j]=widgets[j];
       if(!type.Contains("sdxl")&&!type.Contains("flux")&&!type.Contains("concat"))break;
      }
     }
    }
    api[Convert.ToString(node["id"])]=new Dictionary<string,object>{{"class_type",type},{"title",Get(node,"title")},{"inputs",fields}};
   }
   Api(api);
  }

 }
 static int End(string s,int start){
  bool quoted=false;int level=0;
  for(int i=start;i<s.Length;i++){
   char c=s[i];if(quoted&&c=='\\'){i++;continue;}
   if(c=='"')quoted=!quoted;
   if(quoted)continue;
   if(c=='{')level++;
   else if(c=='}'&&--level==0)return i+1;
  }
  return -1;
 }
 static Dictionary<string,object> Json(string s){
  try{return new JavaScriptSerializer{MaxJsonLength=Limit,RecursionLimit=100}.DeserializeObject(s) as Dictionary<string,object>;}
  catch(Exception){return null;}
 }
 static void Collect(object value,Graph result,bool workflow){
  string str=value as string;
  if(str!=null){
   str=str.Trim();
   if(str.StartsWith("{"))value=Json(str);
   else{if(!workflow&&!str.StartsWith("["))result.Add(Stop.Split(str,2)[0]);return;}
  }
  var obj=value as Dictionary<string,object>;if(obj==null)return;
  var nodes=Get(obj,"nodes") as object[];
  if(nodes!=null){result.Workflow(nodes,Get(obj,"links") as object[]);return;}
  if(workflow)return;
  result.Add(Get(obj,"positive_prompt"));result.Add(Get(obj,"positive"));
  var embedded=Get(obj,"prompt") as Dictionary<string,object>;
  if(embedded!=null){result.Api(embedded);return;}
  result.Add(Get(obj,"prompt") as string);result.Api(obj);
 }
 // A malformed or oversized sibling can prevent deserializing a whole graph.
 // Recover complete ComfyUI node objects individually, keeping graph links.
 static readonly Regex NodeStart=new Regex(@"(?<!\\)""([0-9:]+)""\s*:\s*\{\s*""(?:inputs|class_type)""\s*:");
 static void Recover(string tags,Graph result){
  if(tags.IndexOf("\"inputs\"",StringComparison.Ordinal)<0)return;
  var nodes=new Dictionary<string,object>();
  int pos=0;
  while(pos<tags.Length){
   Match m=NodeStart.Match(tags,pos);
   if(!m.Success)break;
   int start=tags.IndexOf('{',m.Index),end=End(tags,start);
   if(end<0)break;
   var node=Json(tags.Substring(start,end-start));
   if(node!=null&&node.ContainsKey("class_type")&&node.ContainsKey("inputs"))nodes[m.Groups[1].Value]=node;
   pos=end;
  }
  if(nodes.Count==0)return;
  var recovered=new Graph();
  recovered.Api(nodes);
  if(recovered.rooted)foreach(string part in recovered.parts)result.Add(part);
 }
 public static string Extract(string tags){
  if(String.IsNullOrEmpty(tags))return "";
  var prompt=new Graph();var workflow=new Graph();
  int pos=0;Match h=Header.Match(tags);
  // Metadata.Read separates PNG text chunks with a blank line. Parse JSON
  // as a complete object so inner keys are never treated as plain tags.
  while(pos<tags.Length){
   if(h.Success&&h.Index<pos)h=Header.Match(tags,pos);
   int brace=tags.IndexOf('{',pos);
   if(brace>=0&&(!h.Success||brace<h.Index)){
    int end=End(tags,brace);if(end<0)break;
    var obj=Json(tags.Substring(brace,end-brace));
    if(obj!=null){
     if(obj.ContainsKey("prompt"))Collect(Get(obj,"prompt"),prompt,false);
     else Collect(obj,prompt,false);
     Collect(Get(obj,"workflow"),workflow,true);
    }
    pos=end;continue;
   }
   if(!h.Success)break;
   int p=h.Index+h.Length;while(p<tags.Length&&Char.IsWhiteSpace(tags[p]))p++;
   if(p>=tags.Length)break;
   bool ui=h.Groups[1].Value.ToLowerInvariant()=="workflow";

   int stop=tags[p]=='{'?End(tags,p):tags.IndexOf("\n\n",p,StringComparison.Ordinal);
   if(stop<0)stop=tags.Length;
   Collect(tags.Substring(p,stop-p),ui?workflow:prompt,ui);
   pos=stop;
  }
  if(prompt.parts.Count==0||workflow.rooted)foreach(string part in workflow.parts)prompt.Add(part);
  if(prompt.parts.Count==0)Recover(tags,prompt);
  return String.Join("\n",prompt.parts).ToLowerInvariant();
 }
}
