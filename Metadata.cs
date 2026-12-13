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
