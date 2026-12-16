using System;
using System.Collections.Generic;
using System.Collections.Concurrent;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using D = System.Collections.Generic.Dictionary<string,object>;
[assembly:System.Reflection.AssemblyTitle("TransPlus AI Interpreter for Windows")]
[assembly:System.Reflection.AssemblyVersion("0.12.0.0")]
class P {
 public const string Model="qwen3.8-livetranslate-flash-realtime";
 public const string Src="conversation.item.input_audio_transcription.";
 public static string Local=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"TransPlus Interpreter Windows");
 public static D Obj(params object[] a){var d=new D(); for(int i=0;i<a.Length;i+=2) d.Add((string)a[i],a[i+1]);return d;}
 public static string Get(D d,string k){object v;return d!=null&&d.TryGetValue(k,out v)?v as string??"":"";}
 public static D Sub(D d,string k){object v;return d!=null&&d.TryGetValue(k,out v)?v as D:null;}
 public static D Session(string target){return Obj("input_modalities",new[]{"audio"},"output_modalities",new[]{"text"},"audio",Obj("input",Obj("format",Obj("type","pcm","sample_rate",16000))),"translation",Obj("language",target));}
 public static string Safe(string s){return Regex.IsMatch(s??"",@"\A[A-Za-z0-9_.:-]{1,100}\z")?s:"";}
 public static Uri Host(string w,int region){if(!Regex.IsMatch(w,@"\A[a-zA-Z0-9](?:[a-zA-Z0-9-]{0,61}[a-zA-Z0-9])?\z")) throw new Exception("请填写百炼业务空间 ID，不要粘贴完整域名。"); return new Uri("wss://"+w+"."+(region==1?"ap-southeast-1":"cn-beijing")+".maas.aliyuncs.com/api-ws/v1/realtime?model="+Model);}
 [STAThread] static void Main(string[] args){
 Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
 if(args.Length==1&&args[0]=="--self-test"){try{using(var f=new MainForm(true)){f.Show();Application.DoEvents();f.Test();f.Close();} File.WriteAllText(Path.Combine(Local,"self-test-0.12.txt"),"PASS: 0.12 WinForms; confirmed session handoff, failure keeps prior session, namespaced subtitle history; preserves 300 source and target paragraphs; unbroken whole words and punctuation; blank line at paragraph break; top-first subtitles, no scrolling before halfway, then independent center tracking; brand icon; fixed natural paragraphs; no return-to-live button; no WAV in UI, aligned 50/50 workbench; only interpreter layout; 199ms/200ms paragraph boundary, 3 live lines, review pin, independent sizes, pause gate, matched pairs, natural spacing and speaker changes, solid first translation delta, unchanged source not rewritten, unchanged text finals not rewritten, 28pt in both panes; prior regressions passed; no API or capture");}catch(Exception e){File.WriteAllText(Path.Combine(Local,"self-test-0.12.txt"),e.ToString());Environment.ExitCode=1;}return;}
 if(args.Length==1&&args[0]=="--audio-probe"){try{Loopback.Read(null,CancellationToken.None,true);File.WriteAllText(Path.Combine(Local,"audio-probe.txt"),"PASS: default speaker loopback initialized without starting capture");}catch(Exception e){File.WriteAllText(Path.Combine(Local,"audio-probe.txt"),e.Message);Environment.ExitCode=1;}return;}
 Application.Run(new MainForm(false));
 }
 public static void Assert(bool b){if(!b)throw new Exception("Self-test assertion failed");}
}
class CaptionState {
 class Row{public string Lane,Id,Response,Text="",Final="";public bool Done,Hidden;}
 class Timing { public long Start=-1,End=-1;public string Speaker=""; }
 readonly Dictionary<string,Timing> times=new Dictionary<string,Timing>();
 
 static long Number(D d,string k){object x;long n;return d.TryGetValue(k,out x)&&x!=null&&long.TryParse(x.ToString(),out n)?n:-1;}
 static string EpochOf(string item){int slash=item.IndexOf('/' );return slash>0?item.Substring(0,slash):"";}
 bool NewParagraph(string prior,string current){if(EpochOf(prior)!=EpochOf(current))return true;
  Timing a,b;if(!times.TryGetValue(prior,out a)||!times.TryGetValue(current,out b))return true;
  if(a.Speaker.Length>0&&b.Speaker.Length>0&&a.Speaker!=b.Speaker)return true;
  return a.End<0||b.Start<0||b.Start-a.End>=200;
 }
 readonly Dictionary<string,string> links=new Dictionary<string,string>();
 readonly List<Row> rows=new List<Row>(); readonly Dictionary<Tuple<string,string>,Row> rowIndex=new Dictionary<Tuple<string,string>,Row>();readonly HashSet<string> seen=new HashSet<string>();readonly Queue<string> order=new Queue<string>();
 public int Version;
 public void Apply(D e){lock(this){
 var eid=P.Get(e,"event_id");if(eid.Length>0){if(!seen.Add(eid))return;order.Enqueue(eid);if(order.Count>2048)seen.Remove(order.Dequeue());}
 string t=P.Get(e,"type");var id=P.Get(e,"item_id");var rid=P.Get(e,"response_id"); bool src=t.StartsWith(P.Src,StringComparison.Ordinal);
 if((t=="input_audio_buffer.speech_started"||t=="input_audio_buffer.speech_stopped")&&id.Length>0){
  Timing v;if(!times.TryGetValue(id,out v)){v=new Timing();times.Add(id,v);}
  if(t.EndsWith("started")){v.Start=Number(e,"audio_start_ms");object sp;if(e.TryGetValue("speaker_id",out sp)&&sp!=null)v.Speaker=sp.ToString();}
  else v.End=Number(e,"audio_end_ms");
  Version++;return;
 }
 if(t=="conversation.item.created"){
  var item=P.Sub(e,"item");string from=P.Get(e,"previous_item_id"),to=P.Get(item,"id");
  if(P.Get(item,"role")=="assistant"&&from.Length>0&&to.Length>0&&from!=to){
   links[to]=from; Version++;
  }return;
 }
 if(t==P.Src+"delta"||t==P.Src+"completed"||t=="response.text.delta"||t=="response.text.done"){
  if(id.Length==0)return;
  var lane=src?"s":"t";var key=Tuple.Create(lane,id);Row r;
  if(!rowIndex.TryGetValue(key,out r)){r=new Row{Lane=lane,Id=id,Response=rid};rows.Add(r);rowIndex.Add(key,r);}
  if(r.Done||r.Hidden)return;if(r.Response.Length==0)r.Response=rid;
  if(t.EndsWith(".delta"))r.Text+=P.Get(e,"delta");
  else if(src){var final=P.Get(e,"transcript");if(final.Length>0)r.Text=final;r.Done=true;}
  else {r.Final=P.Get(e,"text");if(r.Final.Length>0)r.Text=r.Final;}
  Version++;return;
 }
 if(t=="response.done"){var d=P.Sub(e,"response");rid=P.Get(d,"id");if(rid.Length==0)return;
   foreach(var r in rows.Where(x=>x.Lane=="t"&&x.Response==rid&&!x.Done&&!x.Hidden)){
     if(P.Get(d,"status")=="completed"){if(r.Final.Length>0)r.Text=r.Final;r.Done=true;}else r.Hidden=true;Version++;
   }
 }
 }}
 public List<Tuple<string,bool>> PairView(bool arabic,bool natural){lock(this){
  var output=new List<Tuple<string,bool>>();var used=new HashSet<string>();string prior=null;
  foreach(var src in rows.Where(r=>r.Lane=="s"&&!r.Hidden&&!String.IsNullOrWhiteSpace(r.Text))){
   if(prior!=null&&(!natural||NewParagraph(prior,src.Id)))output.Add(Tuple.Create("",true));
   output.Add(Tuple.Create(src.Text,true));prior=src.Id;
   foreach(var t in rows.Where(r=>r.Lane=="t"&&!r.Hidden&&!String.IsNullOrWhiteSpace(r.Text))){
    string sourceId;if(links.TryGetValue(t.Id,out sourceId)&&sourceId==src.Id){
     output.Add(Tuple.Create("译  "+(arabic?"\u2067":"\u2068")+t.Text+"\u2069",true));used.Add(t.Id);
    }
   }
  }
  foreach(var t in rows.Where(r=>r.Lane=="t"&&!r.Hidden&&!String.IsNullOrWhiteSpace(r.Text)&&!used.Contains(r.Id)))
   output.Add(Tuple.Create((links.ContainsKey(t.Id)?"译（原文未到）  ":"译（待对照）  ")+(arabic?"\u2067":"\u2068")+t.Text+"\u2069",true));
  return output;
 }}
 public List<ReadPair> Paragraphs(bool natural){lock(this){
  var outp=new List<ReadPair>();var used=new HashSet<string>();
  var sr=rows.Where(r=>r.Lane=="s"&&!r.Hidden&&!String.IsNullOrWhiteSpace(r.Text)).OrderBy(r=>EpochOf(r.Id),StringComparer.Ordinal).ToList();
  var bySource=new Dictionary<string,List<Row>>();
  foreach(var t in rows.Where(r=>r.Lane=="t"&&!r.Hidden&&!String.IsNullOrWhiteSpace(r.Text))){
   string id;List<Row> bucket;if(!links.TryGetValue(t.Id,out id))continue;
   if(!bySource.TryGetValue(id,out bucket))bySource[id]=bucket=new List<Row>();bucket.Add(t);
  }
  string prior=null;ReadPair pair=null;
  foreach(var s in sr){
   if(pair==null||!natural||NewParagraph(prior,s.Id)){pair=new ReadPair();outp.Add(pair);}
   pair.Source+=(pair.Source.Length==0?"":"\n")+s.Text;
   List<Row> bucket;if(bySource.TryGetValue(s.Id,out bucket))foreach(var t in bucket){pair.Target+=(pair.Target.Length==0?"":"\n")+t.Text;used.Add(t.Id);}
   prior=s.Id;
  }
  foreach(var t in rows.Where(r=>r.Lane=="t"&&!r.Hidden&&!String.IsNullOrWhiteSpace(r.Text)&&!used.Contains(r.Id)))outp.Add(new ReadPair{Target=t.Text});
  return outp;
 }}
 public List<Tuple<string,bool>> View(string lane){lock(this){return rows.Where(r=>r.Lane==lane&&!r.Hidden&&!String.IsNullOrWhiteSpace(r.Text)).Select(r=>Tuple.Create(r.Text,r.Done)).ToList();}}
}
class Live {
 public readonly CaptionState Captions=new CaptionState();
 public readonly CancellationTokenSource InputStop=new CancellationTokenSource();
 public readonly CancellationTokenSource Abort=new CancellationTokenSource();
 public volatile string Status="正在连接百炼…";
 readonly JavaScriptSerializer j=new JavaScriptSerializer{MaxJsonLength=1024*1024};
 public int Frames;
 static readonly HashSet<string> Languages=new HashSet<string>(new[]{"en","zh","ja","ko","fr","de","es","pt","ru","ar","th","vi","id"});
 string languageChoice;
 public volatile string ActiveLanguage="",LanguageStatus="";
 public bool ChooseLanguage(string code){
  if(!Ready||InputStop.IsCancellationRequested||!Languages.Contains(code))return false;
  Interlocked.Exchange(ref languageChoice,code);LanguageStatus="正在准备切换译出语…";return true;
 }
 public volatile bool Paused,Ready;
 BlockingCollection<byte[]> pending;
 public void TogglePause(){if(!Ready||InputStop.IsCancellationRequested)return;Paused=!Paused;if(Paused&&pending!=null){byte[] discard;while(pending.TryTake(out discard)){} }}

 sealed class StreamLeg {
  public ClientWebSocket Socket;
  public string Lang;
  public Task Output;
  public int Epoch;
 }
 static async Task<StreamLeg> PromoteIfReady(Task<StreamLeg> candidate,StreamLeg current,Action<StreamLeg> retire,Action<Exception> failed){
  try{var fresh=await candidate.ConfigureAwait(false);retire(current);return fresh;}
  catch(Exception e){failed(e);return current;}
 }
 public static void TestConnectionHandoff(){
  var oldLeg=new StreamLeg{Lang="en"};var delayed=new TaskCompletionSource<StreamLeg>();bool retired=false;
  var p=PromoteIfReady(delayed.Task,oldLeg,x=>{P.Assert(x==oldLeg);retired=true;},e=>P.Assert(false));
  P.Assert(!p.IsCompleted&&!retired);
  delayed.SetResult(new StreamLeg{Lang="ja"});P.Assert(p.GetAwaiter().GetResult().Lang=="ja"&&retired);
  retired=false;bool failed=false;var broken=new TaskCompletionSource<StreamLeg>();broken.SetException(new Exception("offline test"));
  P.Assert(PromoteIfReady(broken.Task,oldLeg,x=>retired=true,e=>failed=true).GetAwaiter().GetResult()==oldLeg&&!retired&&failed);
  var cap=new CaptionState();var a=P.Obj("type",P.Src+"completed","item_id","same","transcript","Before");Namespace(a,1);cap.Apply(a);
  var b=P.Obj("type",P.Src+"completed","item_id","same","transcript","After");Namespace(b,2);cap.Apply(b);
  var outp=cap.Paragraphs(true);P.Assert(outp.Count==2&&outp[0].Source=="Before"&&outp[1].Source=="After");
 }
 async Task<StreamLeg> PrepareConnection(Uri uri,string key,string lang,int epoch,CancellationToken token){
  var ws=new ClientWebSocket();
  try{
   using(var setup=CancellationTokenSource.CreateLinkedTokenSource(token)){
    setup.CancelAfter(TimeSpan.FromSeconds(10));
    ws.Options.SetRequestHeader("Authorization","Bearer "+key);
    await ws.ConnectAsync(uri,setup.Token).ConfigureAwait(false);
    await WaitEvent(ws,"session.created",setup.Token).ConfigureAwait(false);
    await Send(ws,"session.update",P.Obj("session",P.Session(lang)),setup.Token).ConfigureAwait(false);
    var confirmed=await WaitEvent(ws,"session.updated",setup.Token).ConfigureAwait(false);
    string chosen=P.Get(P.Sub(P.Sub(confirmed,"session"),"translation"),"language");
    if(chosen.Length>0&&chosen!=lang)throw new SafeError("百炼返回的译出语与选择不一致。");
   }
   return new StreamLeg{Socket=ws,Lang=lang,Epoch=epoch};
  }catch{ws.Abort();ws.Dispose();throw;}
 }
 static void Qualify(D d,string key,string prefix){
  var value=P.Get(d,key);if(value.Length>0)d[key]=prefix+value;
 }
 static void Namespace(D d,int epoch){
  string prefix=epoch.ToString("D8")+"/";
  Qualify(d,"event_id",prefix);Qualify(d,"item_id",prefix);Qualify(d,"response_id",prefix);Qualify(d,"previous_item_id",prefix);
  var item=P.Sub(d,"item");if(item!=null)Qualify(item,"id",prefix);
  var response=P.Sub(d,"response");if(response!=null)Qualify(response,"id",prefix);
 }
 async Task ReceiveScoped(StreamLeg leg,CancellationToken c){
  while(true){
   var d=await Read(leg.Socket,c).ConfigureAwait(false);
   if(P.Get(d,"type")=="session.finished")return;
   Namespace(d,leg.Epoch);Captions.Apply(d);
  }
 }
 async Task FinishConnection(StreamLeg leg,CancellationToken token,bool quiet){
  try{
   using(var end=CancellationTokenSource.CreateLinkedTokenSource(token)){
    end.CancelAfter(3000);await Send(leg.Socket,"session.finish",new D(),end.Token).ConfigureAwait(false);
   }
   if(await Task.WhenAny(leg.Output,Task.Delay(7000,token)).ConfigureAwait(false)!=leg.Output)throw new SafeError("已停止发送音频，但百炼未确认收尾。");
   await leg.Output.ConfigureAwait(false);
  }catch{if(!quiet)throw;}
  finally{leg.Socket.Abort();leg.Socket.Dispose();}
 }
 async Task CleanCandidate(Task<StreamLeg> pendingCandidate){
  try{var next=await pendingCandidate.ConfigureAwait(false);next.Socket.Abort();next.Socket.Dispose();}catch{}
 }
 static string ConnectionMessage(Exception ex){
  var safe=ex as SafeError;if(safe!=null)return safe.Message;
  if(ex is OperationCanceledException)return "连接百炼超时";
  var m=Regex.Match(ex.Message??"",@"\b(401|403|404|429|5[0-9]{2})\b");return "无法连接百炼"+(m.Success?"（HTTP "+m.Value+"）":"");
 }
 public async Task Run(Uri uri,string key,string lang,int device,string wav) {
   var q=new BlockingCollection<byte[]>(20);pending=q;
   StreamLeg active=null;
   Task<StreamLeg> candidate=null;
   Task retired=null,produce=null;
   int epoch=1;
   try{
    using(var open=CancellationTokenSource.CreateLinkedTokenSource(InputStop.Token,Abort.Token))
     active=await PrepareConnection(uri,key,lang,epoch,open.Token).ConfigureAwait(false);
    active.Output=ReceiveScoped(active,Abort.Token);
    Status="同传中 · 正在发送音频";ActiveLanguage=lang;Ready=true;
    produce=Task.Run(()=>{try{if(wav==null && device==-3)Loopback.Read(q,InputStop.Token,false,()=>Paused);else if(wav==null)WaveIn.Read(device,q,InputStop.Token,()=>Paused);else Wav.Read(wav,q,InputStop.Token,()=>Paused);}finally{q.CompleteAdding();}});
    await Task.Run(async ()=>{
     byte[] remaining=null;
     while(!q.IsCompleted||remaining!=null){
      if(produce.IsFaulted)await produce.ConfigureAwait(false);
      if(candidate!=null&&candidate.IsCompleted){
       var prev=active;var fresh=await PromoteIfReady(candidate,active,leg=>{retired=FinishConnection(leg,Abort.Token,true);},err=>LanguageStatus="切换未成功："+ConnectionMessage(err)+"，继续使用原语言。").ConfigureAwait(false);
       candidate=null;
       if(fresh!=prev){
        active=fresh;active.Output=ReceiveScoped(fresh,Abort.Token);ActiveLanguage=fresh.Lang;LanguageStatus="译出语已切换";
       }
      }
      if(active.Output.IsCompleted && candidate==null){
       await active.Output.ConfigureAwait(false);throw new SafeError("百炼连接提前结束。");
      }
      if(candidate==null&&(retired==null||retired.IsCompleted)&&!InputStop.IsCancellationRequested){
       var desired=Interlocked.Exchange(ref languageChoice,null);
       if(desired!=null&&desired!=ActiveLanguage){
        LanguageStatus="正在连接新译出语，原语言继续出字…";
        candidate=PrepareConnection(uri,key,desired,++epoch,Abort.Token);
       }else if(desired!=null)LanguageStatus="";
      }
      if(active.Output.IsCompleted){
       // Do not silently discard frames while a replacement still has a chance to connect.
       // The bounded audio buffer protects the session rather than replaying stale speech.
       await Task.Delay(35,Abort.Token).ConfigureAwait(false);continue;
      }
      if(remaining==null&&!q.TryTake(out remaining,75,Abort.Token))continue;
      if(Paused){remaining=null;continue;}
      using(var frame=CancellationTokenSource.CreateLinkedTokenSource(Abort.Token)){
       frame.CancelAfter(5000);try{await Send(active.Socket,"input_audio_buffer.append",P.Obj("audio",Convert.ToBase64String(remaining)),frame.Token).ConfigureAwait(false);}
       catch(OperationCanceledException){if(Abort.IsCancellationRequested)throw;throw new SafeError("音频发送超时，已停止；请检查网络后再试。");}
      }remaining=null;Interlocked.Increment(ref Frames);
     }
     await produce.ConfigureAwait(false);
    },Abort.Token).ConfigureAwait(false);
    Ready=false;Paused=false;
    if(candidate!=null){var abandoned=candidate;candidate=null;var clean=CleanCandidate(abandoned);GC.KeepAlive(clean);}
    Status="正在接收最后一段字幕…";
    var finishing=active;active=null;await FinishConnection(finishing,Abort.Token,false).ConfigureAwait(false);
    if(retired!=null)await retired.ConfigureAwait(false);
    Status="已结束 · 百炼确认收尾";
   }catch(OperationCanceledException){Status=InputStop.IsCancellationRequested?"已停止":"连接或收尾超时，请检查百炼服务和网络。";}
    catch(WebSocketException ex){Status=ConnectionMessage(ex)+"。请检查网络和百炼状态。";}
    catch(SafeError ex){Status=ex.Message;}
    catch(Exception ex){Status=ex.GetType()==typeof(Exception)?ex.Message:"同传中断（"+ex.GetType().Name+"）。";}
    finally{
     Ready=false;Paused=false;InputStop.Cancel();Abort.Cancel();
     if(active!=null){active.Socket.Abort();active.Socket.Dispose();}
     if(candidate!=null){var clean=CleanCandidate(candidate);GC.KeepAlive(clean);}
    }
 }

 async Task Send(ClientWebSocket ws,string t,D d,CancellationToken cancel,string eventId=null){d["type"]=t;d["event_id"]=eventId??("event_"+Guid.NewGuid().ToString("N"));byte[] b=Encoding.UTF8.GetBytes(new JavaScriptSerializer().Serialize(d));await ws.SendAsync(new ArraySegment<byte>(b),WebSocketMessageType.Text,true,cancel);}
 async Task<D> Read(ClientWebSocket ws,CancellationToken cancel){
  var b=new byte[8192];using(var m=new MemoryStream()){
   WebSocketReceiveResult r;do{r=await ws.ReceiveAsync(new ArraySegment<byte>(b),cancel);
    if(r.MessageType==WebSocketMessageType.Close)throw new SafeError("百炼关闭连接（"+(int)(r.CloseStatus??0)+"）。");
    if(r.MessageType!=WebSocketMessageType.Text||m.Length+r.Count>1024*1024)throw new SafeError("收到无效的百炼事件。");m.Write(b,0,r.Count);
   }while(!r.EndOfMessage);var d=new JavaScriptSerializer{MaxJsonLength=1024*1024}.Deserialize<D>(Encoding.UTF8.GetString(m.ToArray()));
   if(P.Get(d,"type")=="error"||P.Get(d,"code").Length>0){var e=P.Sub(d,"error")??d;var code=P.Safe(P.Get(e,"code"));var id=P.Safe(P.Get(d,"event_id"));
    throw new SafeError("百炼返回错误"+(code!=""?"："+code:"")+(id!=""?"（事件 "+id+"）":"")+"。");}
   return d;
  }
 }
 async Task<D> WaitEvent(ClientWebSocket ws,string t,CancellationToken c){
  while(true){var d=await Read(ws,c).ConfigureAwait(false);if(P.Get(d,"type")==t)return d;}
 }
 class SafeError:Exception{public SafeError(string m):base(m){}}
}