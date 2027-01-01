using System;
using System.IO;
using System.Threading;
using System.Windows;
static class Checks {
 public static int Run(){
  string report=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Test-results.txt");
  string dir=Path.Combine(Path.GetTempPath(),"Lantern-"+Guid.NewGuid().ToString("N"));
  try{
   if(Lantern.ParseVolume("0")!=0||Lantern.ParseVolume("100")!=100||Lantern.ParseVolume("37")!=37||
      Lantern.ParseVolume("-1")!=80||Lantern.ParseVolume("101")!=80||Lantern.ParseVolume("invalid")!=80)
    throw new Exception("Playback volume preference failed.");
   var frozen=new VideoStartup();
   if(frozen.Ready(new byte[]{0},120)||frozen.Ready(new byte[]{1},240)||frozen.Ready(new byte[]{1},900)||
      frozen.Ready(null,6999)||!frozen.Ready(null,7000))throw new Exception("Frozen video startup failed.");
   var moving=new VideoStartup();
   if(moving.Ready(new byte[]{1},120)||moving.Ready(new byte[]{2},240)||!moving.Ready(new byte[]{3},360))
    throw new Exception("Moving video startup failed.");
   Directory.CreateDirectory(dir);
   string prefs=Path.Combine(dir,"Settings.txt");
   if(Lantern.ReadSort(new[]{"manual","recursive"})!=0||Lantern.ReadSort(new[]{"sort=unknown"})!=0)
    throw new Exception("Sort fallback failed.");
   for(int sort=0;sort<4;sort++)for(int mask=0;mask<4;mask++){
    bool autoIndex=(mask&1)!=0,deep=(mask&2)!=0;
    Lantern.WriteSettings(prefs,autoIndex,deep,sort);
    var saved=File.ReadAllLines(prefs);
    if(Lantern.ReadSort(saved)!=sort||saved[0]!=(autoIndex?"automatic":"manual")||saved[1]!=(deep?"recursive":"single"))
     throw new Exception("Sort preference round trip failed.");
   }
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
   string prompts=Path.Combine(dir,"prompts");
   Directory.CreateDirectory(prompts);
   File.WriteAllBytes(Path.Combine(prompts,"category.png"),Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAQAAAAECAIAAAAmkwkpAAAAs3pUWHRwcm9tcHQAAHicnY8xC4MwEIX/itzcoVW7dC0dSjsIdiulhOQIAU1CckpF/O+NsXUQJ7e79x7fvevhAKekB14x79/UWQwr3EpW2wod7BJQ2jbkY8gar0i1Y+QJaTD3rxDQKNmsZn+VM0JpXDfiwgzDEMR05db5fi0e+KGL5kbg4iIFI3LzyI2QbCMEWDIXyVcYhVN1fK8kp7RcQFpWNThRhJET5bi1iZLaOBS/PsMXs+15Q6aCT9cAAAAMSURBVHicY2AgHQAAADQAAXZersMAAAAASUVORK5CYII="));
   File.WriteAllBytes(Path.Combine(prompts,"real.png"),Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAQAAAAECAIAAAAmkwkpAAAAvnpUWHRwcm9tcHQAAHicnY8xD4IwEIX/SnOzgyIursTB6ECCmzGmwqVphLZpDyIh/HdLUQbCxHb33st37zrYwZF1kJfcuSe1Bv0Kl4xXpkQLGwZSmZpcCBntJMlmiNwh8ub24QMKBZ/U/V/NOaHQth1wfoa+92K0cCu5ntMbfuikcl3g7CJ5I3DjwA2Q/UoIcDYViRcYqZVVeC8jK5WYQRpe1jhSEk6sVgVaxtnLq8y92xF7WFtNCqUtFr+C/RcN638fihMBWAAAAAxJREFUeJxjYCAdAAAANAABdl6uwwAAAABJRU5ErkJggg=="));
   using(var db=new Database(Path.Combine(dir,"test.db"))){
    db.Init();Action<string> note=delegate(string value){};
    db.Scan(prompts,CancellationToken.None,note);
    if(db.Find(prompts,"cat",0,0,0,CancellationToken.None).Count!=2)throw new Exception("Full search changed.");
    var matches=db.Find(prompts,"cat",0,3,0,CancellationToken.None);
    if(matches.Count!=1||matches[0].Name!="real.png")throw new Exception("Technical or negative prompt match.");
    if(db.Find(prompts,"cat \"blue sky\"",1,3,2,CancellationToken.None).Count!=1)throw new Exception("Phrase search failed.");
    if(db.Find(prompts,"dog",1,3,0,CancellationToken.None).Count!=1)throw new Exception("Linked text failed.");
    if(db.Find(prompts,"\"CAT\" \"blue sky\"",0,3,0,CancellationToken.None).Count!=1||
       db.Find(prompts,"\"ca\"",0,3,0,CancellationToken.None).Count!=0||
       db.Find(prompts,"\"cat\"",0,2,0,CancellationToken.None).Count!=0||
       db.Find(prompts,"\"real\" \"blue sky\"",0,0,0,CancellationToken.None).Count!=1)
     throw new Exception("Quoted search scopes failed.");
    if(db.Find(prompts,"category",0,3,0,CancellationToken.None).Count!=0)throw new Exception("Filename leaked.");
   }
   if(PromptText.Extract("parameters\nblue sky\nNegative prompt: cat\nSteps: 30")!="blue sky")throw new Exception("Parameters failed.");
   if(PromptText.Extract(@"workflow
{""nodes"":[{""id"":1,""type"":""CLIPTextEncode"",""widgets_values"":[""moon""]}]}")!="moon")throw new Exception("Workflow fallback failed.");
   string edit=@"prompt
{""1"": {""class_type"": ""KSampler"", ""inputs"": {""positive"": [""2"", 0], ""negative"": [""3"", 0], ""seed"": 160123456789012}}, ""2"": {""class_type"": ""Krea2EditGroundedEncode"", ""inputs"": {""prompt"": ""The sign reads \""Silver Lake\""."", ""grounding_px"": 768, ""system_prompt"": ""ignore"", ""clip"": [""4"", 0], ""image"": [""5"", 0]}}, ""3"": {""class_type"": ""Krea2EditGroundedEncode"", ""inputs"": {""prompt"": ""noise"", ""grounding_px"": 768, ""system_prompt"": ""ignore"", ""clip"": [""4"", 0], ""image"": [""5"", 0]}}}";
   string layout=@"workflow
{""nodes"": [{""id"": 1, ""type"": ""KSampler"", ""inputs"": [{""name"": ""positive"", ""link"": 7}, {""name"": ""negative"", ""link"": 8}]}, {""id"": 2, ""type"": ""Krea2EditGroundedEncode"", ""inputs"": [{""name"": ""clip"", ""link"": 4}, {""name"": ""image"", ""link"": 5}], ""widgets_values"": [""The sign reads \""Silver Lake\""."", 768, ""ignore""]}, {""id"": 3, ""type"": ""Krea2EditGroundedEncode"", ""inputs"": [{""name"": ""clip"", ""link"": 4}, {""name"": ""image"", ""link"": 5}], ""widgets_values"": [""noise"", 768, ""ignore""]}], ""links"": [[7, 2, 0, 1, 1, ""CONDITIONING""], [8, 3, 0, 1, 2, ""CONDITIONING""]]}";
   foreach(string input in new[]{edit,layout,edit+"\r\n\r\n"+layout})
    if(PromptText.Extract(input.ToLowerInvariant())!="the sign reads \"silver lake\".")throw new Exception("Grounded edit prompt failed.");
   string switches=@"prompt
{""9:1"": {""inputs"": {""positive"": [""9:2"", 0], ""negative"": [""9:3"", 0]}, ""class_type"": ""KSampler""}, ""9:2"": {""inputs"": {""text"": [""9:4"", 0]}, ""class_type"": ""CLIPTextEncode""}, ""9:3"": {""inputs"": {""conditioning"": [""9:2"", 0]}, ""class_type"": ""ConditioningZeroOut""}, ""9:4"": {""inputs"": {""switch"": [""9:5"", 0], ""on_true"": [""9:6"", 0], ""on_false"": ""unused""}, ""class_type"": ""ComfySwitchNode""}, ""9:5"": {""inputs"": {""value"": true}, ""class_type"": ""PrimitiveBoolean""}, ""9:6"": {""inputs"": {""string_a"": [""9:7"", 0], ""string_b"": """"}, ""class_type"": ""StringConcatenate""}, ""9:7"": {""inputs"": {""source"": [""9:8"", 0]}, ""class_type"": ""PreviewAny""}, ""9:8"": {""inputs"": {""switch"": [""9:9"", 0], ""on_true"": [""9:10"", 0], ""on_false"": [""9:11"", 0]}, ""class_type"": ""ComfySwitchNode""}, ""9:9"": {""inputs"": {""value"": false}, ""class_type"": ""PrimitiveBoolean""}, ""9:10"": {""inputs"": {""prompt"": ""disabled instructions""}, ""class_type"": ""TextGenerate""}, ""9:11"": {""inputs"": {""value"": ""silver convertible""}, ""class_type"": ""PrimitiveStringMultiline""}}";
   if(PromptText.Extract(switches.ToLowerInvariant())!="silver convertible")throw new Exception("Nested switch selection failed.");
   string damaged=edit.Substring(0,edit.Length-1)+",\"4\":{\"inputs\":{\"unsupported\":!},\"class_type\":\"Other\"}}";
   if(PromptText.Extract(damaged)!="the sign reads \"silver lake\".")throw new Exception("Individual node recovery failed.");
   string named=@"workflow
{""nodes"":[{""id"":1,""type"":""KSampler"",""inputs"":[{""name"":""positive"",""link"":7},{""name"":""negative"",""link"":8}]},{""id"":2,""type"":""Custom"",""widgets_values_named"":{""prompt"":""harbor"",""system_prompt"":""ignore""}},{""id"":3,""type"":""Custom"",""widgets_values_named"":{""prompt"":""noise""}}],""links"":[[7,2,0,1,1],[8,3,0,1,2]]}";
   if(PromptText.Extract(named)!="harbor")throw new Exception("Named prompt widgets failed.");
   string api=@"prompt
{""1"":{""class_type"":""KSampler"",""inputs"":{""positive"":[""2"",0],""negative"":[""3"",0]}},""2"":{""class_type"":""CLIPTextEncode"",""inputs"":{""text"":[""4"",0]}},""3"":{""class_type"":""CLIPTextEncode"",""inputs"":{""text"":""unwanted""}},""4"":{""class_type"":""StringConcat"",""inputs"":{""text_c"":""horizon"",""string_2"":[""5"",0],""category"":""technical""}},""5"":{""class_type"":""String"",""inputs"":{""input_text"":""red car""}}}";
   string visual=@"workflow
{""nodes"":[{""id"":1,""type"":""KSampler"",""inputs"":[{""name"":""positive"",""link"":1},{""name"":""negative"",""link"":2}]},{""id"":2,""type"":""CLIPTextEncode"",""inputs"":[{""name"":""text"",""link"":3}],""widgets_values"":[""stale""]},{""id"":3,""type"":""CLIPTextEncode"",""widgets_values"":[""unwanted""]},{""id"":4,""type"":""PrimitiveStringMultiline"",""widgets_values"":[""midnight sedan""]},{""id"":5,""type"":""CLIPTextEncode"",""widgets_values"":[""unrelated""]}],""links"":[[1,2,0,1,1,""CONDITIONING""],[2,3,0,1,2,""CONDITIONING""],[3,4,0,2,0,""STRING""]]}";
   string merged=PromptText.Extract(api+"\n\n"+visual);
   foreach(string needed in new[]{"red car","horizon","midnight sedan"})
    if(!merged.Contains(needed))throw new Exception("Missing linked prompt: "+needed);
   foreach(string blocked in new[]{"stale","unwanted","unrelated","technical","category"})
    if(merged.Contains(blocked))throw new Exception("Unexpected workflow match: "+blocked);
   if(PromptText.Extract(visual)!="midnight sedan")throw new Exception("Workflow-only text link failed.");
   using(var db=new Database(Path.Combine(dir,"test.db"))){
    db.Init();
    var hit=db.Find(prompts,"dog",0,3,0,CancellationToken.None);
    if(hit.Count!=1||!db.IndexedPrompt(hit[0]).Contains("dog"))throw new Exception("Indexed prompt lookup failed.");
   }
   File.WriteAllBytes(Path.Combine(prompts,"church.png"),Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAIAAAACCAIAAAD91JpzAAAAHHRFWHRwYXJhbWV0ZXJzAGNhdGhlZHJhbCBjYXRnaXJsGFc93wAAAAtJREFUeJxjYEAGAAAOAAGpkXOxAAAAAElFTkSuQmCC"));
   using(var db=new Database(Path.Combine(dir,"test.db"))){
    db.Scan(prompts,CancellationToken.None,delegate(string value){});
    if(db.Find(prompts,"cat",0,3,0,CancellationToken.None).Count!=2||
       db.Find(prompts,"\"cat\"",0,3,0,CancellationToken.None).Count!=1||
       db.Find(prompts,"\"cathedral catgirl\"",0,1,0,CancellationToken.None).Count!=1)
     throw new Exception("Whole-word prompt search failed.");
   }
   // Navigation and playback checks
   string nested=Path.Combine(prompts,"nested %_");
   Directory.CreateDirectory(nested);
   File.Copy(Path.Combine(prompts,"real.png"),Path.Combine(nested,"real.png"));
   using(var db=new Database(Path.Combine(dir,"test.db"))){
    int skipped;
    var paths=Database.Folders(prompts,true,dir,CancellationToken.None,out skipped);
    if(paths.Count!=2||skipped!=0||Database.Folders(prompts,false,dir,CancellationToken.None,out skipped).Count!=1)throw new Exception("Folder enumeration failed");
    if(db.Find(prompts,"real",0,2,0,CancellationToken.None,paths).Count!=1)throw new Exception("Unexpected automatic indexing");
    db.Scan(nested,CancellationToken.None,delegate(string value){});
    var both=db.Find(prompts,"\"cat\"",1,3,2,CancellationToken.None,paths);
    if(both.Count!=2||both[0].Path==both[1].Path||!File.Exists(both[0].Path)||!File.Exists(both[1].Path))throw new Exception("Nested prompt paths failed");
    if(db.Find(prompts,"real",0,2,0,CancellationToken.None).Count!=1||db.Find(prompts,"",0,0,0,CancellationToken.None,paths).Count!=4)throw new Exception("Scope isolation failed");
    Directory.Delete(nested,true);
    paths=Database.Folders(prompts,true,dir,CancellationToken.None,out skipped);
    if(db.Find(prompts,"real",0,2,0,CancellationToken.None,paths).Count!=1)throw new Exception("Deleted subtree still included");
   }
   string movie=Path.Combine(dir,"movie.mp4");
   byte[] boxes={0,0,0,16,109,111,111,118,0,0,0,8,117,100,116,97,0,0,0,9,109,100,97,116,42};
   File.WriteAllBytes(movie,boxes);
   string copy=Metadata.PlaybackCopy(movie,dir,CancellationToken.None);
   byte[] changed=File.ReadAllBytes(copy);
   if(changed.Length!=boxes.Length||changed[24]!=42||File.ReadAllBytes(movie)[12]!=117||System.Text.Encoding.ASCII.GetString(changed,12,4)!="free")throw new Exception("MP4 compatibility copy failed");
   File.WriteAllText(report,"Passed: prompt isolation, linked text, parameters, workflow fallback, PNG decoding, compressed metadata, workflow extraction, SQLite, search, Unicode, cache reuse, deletion detection and media type checks.");
   return 0;
  }catch(Exception ex){try{File.WriteAllText(report,ex.ToString());}catch{}if(Environment.GetEnvironmentVariable("CI")!="true")MessageBox.Show(ex.ToString(),"Lantern checks");return 1;}
  finally{try{Directory.Delete(dir,true);}catch{}}
 }
}
