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

class MainForm:Form {
 class Lang{public string Code,Name;public override string ToString(){return Name;}}
 static readonly string[] Codes={"en","zh","ja","ko","fr","de","es","pt","ru","ar","th","vi","id"};
 static readonly string[] Names={"英语","简体中文","日语","韩语","法语","德语","西班牙语","葡萄牙语","俄语","阿拉伯语","泰语","越南语","印度尼西亚语"};
 readonly Color blue=Color.FromArgb(20,76,147), ink=Color.FromArgb(22,33,51), gray=Color.FromArgb(98,110,127);
 readonly ComboBox src=new ComboBox(), tgt=new ComboBox(), input=new ComboBox(), region=new ComboBox();
 readonly TextBox key=new TextBox(),space=new TextBox();
 readonly Button start=new Button(),stop=new Button(),save=new Button(),forget=new Button();
 readonly Label status=new Label(),fileLabel=new Label();
 readonly RichTextBox orig=new RichTextBox(),trans=new RichTextBox(),pairedText=new RichTextBox();
 readonly ComboBox viewMode=new ComboBox();
 TableLayoutPanel splitView; Control pairedView,originalFrame,translationFrame;
 readonly InterpreterBoard workbench=new InterpreterBoard{Dock=DockStyle.Fill};
 readonly Button apiButton=new Button(),pause=new Button();
 FlowLayoutPanel apiFields; Label apiHint;
 bool sideLayout;
 string prevPaired="";

 readonly NumericUpDown fontSize=new NumericUpDown{Minimum=10,Maximum=44,Value=18,Width=51,Dock=DockStyle.Right};
 readonly NumericUpDown targetFont=new NumericUpDown{Minimum=10,Maximum=44,Value=16,Width=51,Dock=DockStyle.Right,AccessibleName="译文字号"};
 string prevOriginal="",prevTranslation="";int sourceEdits,targetEdits;
 readonly string fontPath=Path.Combine(P.Local,"workbench-font-sizes.txt");
 readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
 Live live; CaptionState board;int version=-1;
 string vault=Path.Combine(P.Local,"cloud-settings.dpapi");
 static readonly byte[] Purpose=Encoding.UTF8.GetBytes("TransPlusInterpreter.Windows.v1");
 bool busy;readonly bool selfTest;
 public MainForm(bool test){selfTest=test;
  Text="译加 AI 同传 · Windows 0.12";ClientSize=new Size(930,720);MinimumSize=new Size(830,650);StartPosition=FormStartPosition.CenterScreen;
  Font=new Font("Microsoft YaHei UI",10);BackColor=Color.FromArgb(246,248,252);ForeColor=ink;AutoScaleMode=AutoScaleMode.Dpi;
  var root=new TableLayoutPanel{Dock=DockStyle.Fill,Padding=new Padding(24,18,24,16),ColumnCount=1,RowCount=8};
  foreach(var n in new[]{47,35,40,0,34})root.RowStyles.Add(new RowStyle(SizeType.Absolute,n));
  root.RowStyles.Add(new RowStyle(SizeType.Percent,50));root.RowStyles.Add(new RowStyle(SizeType.Percent,50));root.RowStyles.Add(new RowStyle(SizeType.Absolute,34));
  Controls.Add(root);
  Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  var titlePanel=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0)};
  titlePanel.Controls.Add(new Label{Text="译加 AI 同传",Font=new Font(Font.FontFamily,22,FontStyle.Bold),Dock=DockStyle.Fill,ForeColor=blue,Padding=new Padding(8,0,0,0)});
  if(Icon!=null)titlePanel.Controls.Add(new PictureBox{Dock=DockStyle.Left,Width=36,Image=Icon.ToBitmap(),SizeMode=PictureBoxSizeMode.CenterImage,AccessibleName="译加 LOGO"});
  root.Controls.Add(titlePanel,0,0);
  var subtitleTools=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0),Padding=new Padding(0,2,0,4)};
  subtitleTools.Controls.Add(new Label{Text="千问 LiveTranslate 3.8",Dock=DockStyle.Fill,ForeColor=gray});

  Setup(viewMode,116);viewMode.Items.AddRange(new object[]{"译员工作台"});viewMode.SelectedIndex=0;viewMode.Dock=DockStyle.Right;viewMode.AccessibleName="字幕显示方式";

  root.Controls.Add(subtitleTools,0,1);
  fontSize.AccessibleName="原文字号";
  var lang=Flow();root.Controls.Add(lang,0,2);
  Setup(src,160); Setup(tgt,145); Setup(input,205); Setup(region,105);
  src.Items.Add("自动识别（千问 3.8）");src.SelectedIndex=0;src.Enabled=false;
  for(int i=0;i<Codes.Length;i++)tgt.Items.Add(new Lang{Code=Codes[i],Name=Names[i]});tgt.SelectedIndex=0; tgt.SelectedIndexChanged+=(s,e)=>{if(busy&&live!=null&&tgt.SelectedItem!=null)live.ChooseLanguage(((Lang)tgt.SelectedItem).Code);version=-1;Render();};
  lang.Controls.AddRange(new Control[]{L("译入语"),src,L("译出语"),tgt,L("音源"),input});
  input.Items.Add(new WaveIn.Dev{Id=-3,Name="电脑声音 · 默认扬声器"}); foreach(var device in WaveIn.Devices())input.Items.Add(device);
  input.SelectedIndex=0;
  fileLabel.ForeColor=gray;fileLabel.AutoEllipsis=true;fileLabel.Text="默认只在点击「开始同传」后采音或传输。";fileLabel.Dock=DockStyle.Fill;
  var cfg=Flow();apiFields=cfg;
  key.UseSystemPasswordChar=true;key.Width=145;key.MaxLength=512;space.Width=128;space.MaxLength=63;region.Items.AddRange(new object[]{"北京","新加坡"});region.SelectedIndex=0;
  B(save,"安全保存",82,false);B(forget,"清除 Key",83,false);
  cfg.Controls.AddRange(new Control[]{L("地域"),region,L("业务空间 ID"),space,L("API Key"),key,save,forget});
  var actions=new TableLayoutPanel{Dock=DockStyle.Fill,ColumnCount=6,Margin=new Padding(0)};
  foreach(int n in new[]{108,83,81,74,254})actions.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute,n));actions.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
  B(start,"开始同传",104,true);B(stop,"停止",76,false);
  B(pause,"暂停",76,false);B(apiButton,"设置",68,false);
  actions.Controls.Add(start,0,0);actions.Controls.Add(pause,1,0);actions.Controls.Add(stop,2,0);actions.Controls.Add(apiButton,3,0);
  var fontTools=Flow();fontTools.AccessibleName="设置旁的原文与译文字号";fontSize.Dock=targetFont.Dock=DockStyle.None;fontSize.Margin=targetFont.Margin=new Padding(0,3,9,0);
  fontTools.Controls.AddRange(new Control[]{L("原文字号"),fontSize,L("译文字号"),targetFont});
  actions.Controls.Add(fontTools,4,0);actions.Controls.Add(fileLabel,5,0);
  apiButton.Click+=(s,e)=>ShowApi();
  pause.Enabled=false;pause.Click+=(s,e)=>{if(live!=null){live.TogglePause();RefreshPause();}};
  root.Controls.Add(actions,0,4);
  var captionHost=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0)};
  splitView=new TableLayoutPanel{Dock=DockStyle.Fill,RowCount=2,ColumnCount=1,Margin=new Padding(0)};
  splitView.RowStyles.Add(new RowStyle(SizeType.Percent,50));splitView.RowStyles.Add(new RowStyle(SizeType.Percent,50));
  originalFrame=Frame("原文",orig);translationFrame=Frame("译文",trans);
  splitView.Controls.Add(originalFrame,0,0);splitView.Controls.Add(translationFrame,0,1);
  pairedView=Frame("上下对照  ·  原文在上，同段译文在下",pairedText);
  captionHost.Controls.Add(splitView);captionHost.Controls.Add(pairedView);captionHost.Controls.Add(workbench);
  root.Controls.Add(captionHost,0,5);root.SetRowSpan(captionHost,2); SwitchView();
  viewMode.SelectedIndexChanged+=(s,e)=>SwitchView();
  status.Text="就绪  ·  API Key 仅在本机保存";status.ForeColor=gray;status.Dock=DockStyle.Fill;status.TextAlign=ContentAlignment.MiddleLeft;status.AutoEllipsis=true;root.Controls.Add(status,0,7);
  stop.Enabled=false;
  input.SelectedIndexChanged+=(s,e)=>{FileStatus();};
  start.Click+=async (s,e)=>await Start();stop.Click+=(s,e)=>{if(live!=null){live.InputStop.Cancel();stop.Enabled=false;status.Text="正在停止采音…";}};
  save.Click+=(s,e)=>{try{ValidateProfile();Directory.CreateDirectory(P.Local);var j=new JavaScriptSerializer();var bytes=Encoding.UTF8.GetBytes(j.Serialize(new[]{space.Text.Trim(),key.Text.Trim(),region.SelectedIndex.ToString(),((Lang)tgt.SelectedItem).Code}));
   File.WriteAllBytes(vault,ProtectedData.Protect(bytes,Purpose,DataProtectionScope.CurrentUser));Array.Clear(bytes,0,bytes.Length);status.Text="已使用 Windows 当前账号加密保存。";}catch(Exception ex){status.Text=ex.GetType()==typeof(Exception)?ex.Message:"未能安全保存配置。";}};
  forget.Click+=(s,e)=>{try{File.Delete(vault);key.Clear();status.Text="本应用保存的 API Key 已清除。";}catch{status.Text="未能清除保存的 Key。";}};
  FormClosing+=(s,e)=>{if(busy&&live!=null){e.Cancel=true;live.InputStop.Cancel();status.Text="请等会话收尾后关闭。";}else timer.Stop();};
  Shown+=(s,e)=>{if(!test){LoadSettings();try{int a,b;if(File.Exists(fontPath)){var parts=File.ReadAllText(fontPath).Split(',');if(parts.Length==2&&Int32.TryParse(parts[0],out a)&&Int32.TryParse(parts[1],out b)&&a>=10&&a<=44&&b>=10&&b<=44){fontSize.Value=a;targetFont.Value=b;}}}catch{}timer.Start();}};
  fontSize.ValueChanged+=(s,e)=>FontsChanged(test);
  targetFont.ValueChanged+=(s,e)=>FontsChanged(test);
  SetFont(orig,(int)fontSize.Value);SetFont(trans,(int)targetFont.Value);SetFont(pairedText,(int)fontSize.Value);
  save.Click+=(s,e)=>{if(apiHint!=null)apiHint.Text=status.Text;};
  forget.Click+=(s,e)=>{if(apiHint!=null)apiHint.Text=status.Text;};
  timer.Interval=120;timer.Tick+=(s,e)=>{if(live!=null&&busy){string msg=live.Paused?"已暂停 · 不发送新音频":live.Status;
   int ix=Array.IndexOf(Codes,live.ActiveLanguage);if(ix>=0)msg+="  ·  当前译出："+Names[ix];if(live.LanguageStatus.Length>0)msg+="  ·  "+live.LanguageStatus;
   status.Text=msg;RefreshPause();}Render();};
 }
 void ShowApi(){
  using(var f=new Form{Text="千问 API 设置",StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MaximizeBox=false,MinimizeBox=false,ShowInTaskbar=false,ClientSize=new Size(790,128),Font=Font,Padding=new Padding(16)}){
   apiHint=new Label{Dock=DockStyle.Fill,Text="API Key 仅在本机保存。同传开始前不会连接百炼。",ForeColor=gray,AutoEllipsis=true};
   var bottom=new Button{Text="完成",Dock=DockStyle.Bottom,Height=29,DialogResult=DialogResult.OK};
   apiFields.Dock=DockStyle.Top;apiFields.Height=41;f.Controls.Add(apiHint);f.Controls.Add(apiFields);f.Controls.Add(bottom);f.AcceptButton=bottom;
   try{f.ShowDialog(this);}finally{f.Controls.Remove(apiFields);apiHint=null;}
  }
 }
 void FontsChanged(bool test){
  SetFont(orig,(int)fontSize.Value);SetFont(trans,(int)targetFont.Value);SetFont(pairedText,(int)fontSize.Value);
  version=-1;Render();
  if(!test)try{File.WriteAllText(fontPath,((int)fontSize.Value)+","+((int)targetFont.Value));}catch{}
 }
 void RefreshPause(){pause.Enabled=busy&&live!=null&&live.Ready&&!live.InputStop.IsCancellationRequested;pause.Text=live!=null&&live.Paused?"继续":"暂停";tgt.Enabled=!busy||(live!=null&&live.Ready&&!live.InputStop.IsCancellationRequested);}
 void FileStatus(){fileLabel.Text="只在开始同传后采音 · 不存录音";}
 void LoadSettings(){try{if(!File.Exists(vault))return;var b=ProtectedData.Unprotect(File.ReadAllBytes(vault),Purpose,DataProtectionScope.CurrentUser);var a=new JavaScriptSerializer().Deserialize<string[]>(Encoding.UTF8.GetString(b));Array.Clear(b,0,b.Length);space.Text=a[0];key.Text=a[1];region.SelectedIndex=a[2]=="1"?1:0;int t=Array.IndexOf(Codes,a[3]);if(t>=0)tgt.SelectedIndex=t;}catch{status.Text="本机保存的配置无法读取，可重新输入并保存。";}}
 void ValidateProfile(){P.Host(space.Text.Trim(),region.SelectedIndex);if(!Regex.IsMatch(key.Text.Trim(),@"\A[A-Za-z0-9._-]{10,400}\z"))throw new Exception("请在软件中粘贴完整的百炼 API Key。");}
 async Task Start(){if(busy)return;try{ValidateProfile();}catch(Exception ex){status.Text=ex.Message;return;}
  var lang=(Lang)tgt.SelectedItem;var dev=(WaveIn.Dev)input.SelectedItem;
  if(MessageBox.Show(this,"继续后，「"+dev.Name+"」的音频将发送到阿里云百炼进行实时同传，可能产生 API 费用。\n译入语：自动识别；译出语："+lang.Name+"\n\n是否开始？","开始千问实时同传",MessageBoxButtons.YesNo,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  live=new Live();board=live.Captions;workbench.ReturnLive();version=-1;Render();Toggle(true);
  try{await live.Run(P.Host(space.Text.Trim(),region.SelectedIndex),key.Text.Trim(),lang.Code,dev.Id,null);}
  finally{Render();status.Text=live.Status;Toggle(false);}
 }
 void Toggle(bool b){busy=b;RefreshPause();apiButton.Enabled=!b;start.Enabled=!b;stop.Enabled=b;key.Enabled=space.Enabled=region.Enabled=input.Enabled=save.Enabled=forget.Enabled=!b;}
 void SwitchView(){
  bool pair=false,side=false,desk=true;
  if(!pair&&sideLayout!=side){
   splitView.SuspendLayout();
   try{
    splitView.Controls.Remove(originalFrame);splitView.Controls.Remove(translationFrame);splitView.ColumnStyles.Clear();splitView.RowStyles.Clear();
    splitView.RowCount=side?1:2;splitView.ColumnCount=side?2:1;
    for(int n=0;n<splitView.RowCount;n++)splitView.RowStyles.Add(new RowStyle(SizeType.Percent,100f/splitView.RowCount));
    for(int n=0;n<splitView.ColumnCount;n++)splitView.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100f/splitView.ColumnCount));
    originalFrame.Margin=side?new Padding(0,9,6,2):new Padding(0,9,0,2);
    translationFrame.Margin=side?new Padding(6,9,0,2):new Padding(0,9,0,2);
    splitView.Controls.Add(originalFrame,0,0);splitView.Controls.Add(translationFrame,side?1:0,side?0:1);sideLayout=side;
   }finally{splitView.ResumeLayout(true);}
  }
  splitView.Visible=!pair&&!desk;pairedView.Visible=pair;workbench.Visible=desk;if(desk)workbench.BringToFront();else if(pair)pairedView.BringToFront();else splitView.BringToFront();version=-1;Render();
 }
 void SetFont(RichTextBox box,int size){box.Font=new Font(Font.FontFamily,size,FontStyle.Regular);}
 void Render(){if(board==null||version==board.Version)return;version=board.Version;
  if(selfTest&&UpdateText(orig,board.View("s"),false,ref prevOriginal))sourceEdits++;
  bool rtl=((Lang)tgt.SelectedItem).Code=="ar";
  if(selfTest&&UpdateText(trans,board.View("t"),rtl,ref prevTranslation))targetEdits++;
  if(selfTest)UpdateText(pairedText,board.PairView(rtl,true),false,ref prevPaired);
  workbench.UpdateBoard(board.Paragraphs(true),(int)fontSize.Value,(int)targetFont.Value,rtl);
 }
 [StructLayout(LayoutKind.Sequential)]struct ScrollInfo{public uint Size,Mask;public int Min,Max;public uint Page;public int Pos,Track;}
 [StructLayout(LayoutKind.Sequential)]struct Pt{public int X,Y;}
 [DllImport("user32.dll")]static extern bool GetScrollInfo(IntPtr h,int bar,ref ScrollInfo info);
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,IntPtr l);
 [DllImport("user32.dll")]static extern IntPtr SendMessage(IntPtr h,int m,IntPtr w,ref Pt l);
 static bool UpdateText(RichTextBox box,List<Tuple<string,bool>> rows,bool rtl,ref string old){
  var sb=new StringBuilder();
  foreach(var r in rows)sb.Append(r.Item1.Replace("\r\n","\n").Replace('\r','\n').Replace("\0","")).Append('\n');
  string next=sb.ToString();var dir=rtl?RightToLeft.Yes:RightToLeft.No;
  if(old==next){if(box.RightToLeft!=dir)box.RightToLeft=dir;return false;}
  if(box.RightToLeft!=dir)box.RightToLeft=dir;
  int prefix=0,limit=Math.Min(old.Length,next.Length);
  while(prefix<limit&&old[prefix]==next[prefix])prefix++;
  if(prefix>0&&Char.IsHighSurrogate(next[prefix-1]))prefix--;
  var h=box.Handle;var si=new ScrollInfo{Size=(uint)Marshal.SizeOf(typeof(ScrollInfo)),Mask=7};
  int sel=box.SelectionStart,len=box.SelectionLength;
  bool follow=len==0&&(!GetScrollInfo(h,1,ref si)||si.Pos+(long)si.Page>=si.Max-6);
  var pt=new Pt();if(!follow)SendMessage(h,0x04DD,IntPtr.Zero,ref pt);
  bool visible=box.Visible;if(visible)SendMessage(h,11,IntPtr.Zero,IntPtr.Zero);
  try{
   int cut=Math.Min(prefix,box.TextLength);box.Select(cut,box.TextLength-cut);
   if(next.Length==prefix)box.Text=next;else box.SelectedText=next.Substring(prefix);
   old=next;
   if(follow){box.Select(box.TextLength,0);box.ScrollToCaret();}
   else{int restore=Math.Min(sel,box.TextLength);box.Select(restore,Math.Min(len,box.TextLength-restore));SendMessage(h,0x04DE,IntPtr.Zero,ref pt);}
  }finally{if(visible){SendMessage(h,11,new IntPtr(1),IntPtr.Zero);box.Invalidate();}}
  return true;
 }
 static FlowLayoutPanel Flow(){return new FlowLayoutPanel{Dock=DockStyle.Fill,WrapContents=false,Margin=new Padding(0)};}
 static Label L(string t){return new Label{Text=t,AutoSize=true,Margin=new Padding(1,8,7,0)};}
 void Setup(ComboBox c,int width){c.Width=width;c.DropDownStyle=ComboBoxStyle.DropDownList;c.Margin=new Padding(0,3,14,0);}
 void B(Button b,string t,int w,bool primary){b.Text=t;b.Width=w;b.Height=30;b.FlatStyle=FlatStyle.Flat;b.Margin=new Padding(0,0,6,0);b.ForeColor=primary?Color.White:blue;b.BackColor=primary?blue:Color.White;b.FlatAppearance.BorderColor=Color.FromArgb(194,209,227);}
 Control Frame(string name,RichTextBox r){var p=new Panel{Dock=DockStyle.Fill,Margin=new Padding(0,9,0,2),BackColor=Color.White,Padding=new Padding(14,6,14,10)};
  r.Dock=DockStyle.Fill;r.Font=new Font(Font.FontFamily,16);r.BackColor=Color.White;r.ForeColor=(r==trans?blue:ink);r.HideSelection=true;r.BorderStyle=BorderStyle.None;r.ReadOnly=true;r.DetectUrls=false;
  var h=new Label{Text=name,Dock=DockStyle.Top,Height=32,ForeColor=gray,Font=new Font(Font.FontFamily,10,FontStyle.Bold)};p.Controls.Add(r);p.Controls.Add(h);return p;}
 public void Test(){
  P.Assert(src.Items.Count==1&&!src.Enabled&&tgt.Items.Count==13&&input.Items.Cast<WaveIn.Dev>().All(x=>x.Id!=-2)&&!Controls.Find("pick",true).Any());
  foreach(string lang in Codes)P.Assert(P.Get(P.Sub(P.Session(lang),"translation"),"language")==lang&&!P.Session(lang).ContainsKey("input_audio_transcription"));
  P.Assert(P.Host("ws-example",0).Host=="ws-example.cn-beijing.maas.aliyuncs.com"); P.Assert(P.Host("ws-example",1).Query=="?model="+P.Model);
  try{P.Host("evil.example",0);throw new InvalidOperationException();}catch(InvalidOperationException){throw;}catch(Exception){}
  board=new CaptionState();
  board.Apply(P.Obj("type",P.Src+"delta","item_id","s","delta","Hello","event_id","e1"));
  board.Apply(P.Obj("type",P.Src+"delta","item_id","s","delta","Hello","event_id","e1"));
  board.Apply(P.Obj("type","response.text.delta","item_id","t","response_id","r","delta","你"));Render();
  P.Assert(orig.Text.Trim()=="Hello"&&trans.Text.Trim()=="你");
  P.Assert(trans.ForeColor.ToArgb()==blue.ToArgb());
  int se=sourceEdits,te=targetEdits;
  board.Apply(P.Obj("type","response.text.delta","item_id","t","response_id","r","delta","好"));Render();
  P.Assert(orig.Text.Trim()=="Hello"&&sourceEdits==se&&targetEdits==te+1&&trans.Text.Trim()=="你好");
  te=targetEdits;
  board.Apply(P.Obj("type","response.text.done","item_id","t","response_id","r","text","你好"));Render();
  P.Assert(targetEdits==te&&trans.ForeColor.ToArgb()==blue.ToArgb());
  fontSize.Value=28;targetFont.Value=22;
  P.Assert(pairedText.Font.Size==28&&orig.Font.Size==28&&trans.Font.Size==22&&orig.Text.Trim()=="Hello"&&trans.Text.Trim()=="你好");
  board.Apply(P.Obj("type",P.Src+"completed","item_id","s","transcript","Hello."));
  board.Apply(P.Obj("type","response.text.done","item_id","t","response_id","r","text","你好"));
  board.Apply(P.Obj("type","response.done","response",P.Obj("id","r","status","cancelled")));Render();P.Assert(trans.Text.Trim()=="");
  board.Apply(P.Obj("type","response.text.done","item_id","u","response_id","z","text","Bonjour"));
  board.Apply(P.Obj("type","response.done","response",P.Obj("id","z","status","completed")));Render();
  P.Assert(orig.Text.Trim()=="Hello."&&trans.Text.Trim()=="Bonjour"&&board.View("t")[0].Item2);
  board.Apply(P.Obj("type",P.Src+"delta","item_id","s2","delta","Second."));
  board.Apply(P.Obj("type","conversation.item.created","previous_item_id","s2","item",P.Obj("id","p2","role","assistant")));
  board.Apply(P.Obj("type","response.text.delta","item_id","p2","response_id","r2","delta","Deuxième."));
  board.Apply(P.Obj("type","conversation.item.created","previous_item_id","s","item",P.Obj("id","u","role","assistant")));
  Render();
  P.Assert(pairedText.Text.Contains("Hello.\n译  \u2068Bonjour\u2069\n\nSecond.\n译  \u2068Deuxième.\u2069"));
  board.Apply(P.Obj("type","input_audio_buffer.speech_started","item_id","s","audio_start_ms",0,"speaker_id",1));
  board.Apply(P.Obj("type","input_audio_buffer.speech_stopped","item_id","s","audio_end_ms",1100));
  board.Apply(P.Obj("type","input_audio_buffer.speech_started","item_id","s2","audio_start_ms",1299,"speaker_id",1));Render();
  P.Assert(pairedText.Text.Contains("Bonjour\u2069\nSecond."));
  
  board.Apply(P.Obj("type","input_audio_buffer.speech_started","item_id","s2","audio_start_ms",1300,"speaker_id",1));Render();
  P.Assert(pairedText.Text.Contains("Bonjour\u2069\n\nSecond."));
  board.Apply(P.Obj("type","input_audio_buffer.speech_started","item_id","s2","audio_start_ms",1200,"speaker_id",2));Render();
  P.Assert(pairedText.Text.Contains("Bonjour\u2069\n\nSecond."));
  P.Assert(viewMode.Items.Count==1&&viewMode.Parent==null&&workbench.Visible);
  P.Assert(workbench.Visible&&!pairedView.Visible&&orig.Font.Size==28&&trans.Font.Size==22);
  workbench.UpdateBoard(new List<ReadPair>{new ReadPair{Source="First",Target="第一句"}},18,16,false);
  int firstLeft=workbench.SourceLiveLine,firstRight=workbench.TargetLiveLine;
  P.Assert(workbench.Position==0&&firstLeft<workbench.Midline-40&&firstRight<workbench.Midline-40);
  workbench.UpdateBoard(new List<ReadPair>{new ReadPair{Source="First",Target="第一句"},new ReadPair{Source="Second",Target="第二句"}},18,16,false);
  P.Assert(workbench.Position==0&&workbench.SourceLiveLine>firstLeft&&workbench.TargetLiveLine>firstRight&&workbench.SourceLiveLine<workbench.Midline&&workbench.TargetLiveLine<workbench.Midline);
  var records=Enumerable.Range(1,16).Select(n=>new ReadPair{Source="Original "+n,Target="Translated "+n}).ToList();
  workbench.UpdateBoard(records,18,16,false);
  P.Assert(Math.Abs(workbench.SourcePaneWidth-workbench.TargetPaneWidth)<=1); P.Assert(workbench.SourceLines==16&&workbench.TargetLines==16&&workbench.LineColor(false,12)!=workbench.LineColor(false,13)&&workbench.LineColor(true,13)==workbench.LineColor(true,15));
  P.Assert(workbench.Position>0);workbench.Review(0);
  records.Add(new ReadPair{Source="Growing source only"});workbench.UpdateBoard(records,18,16,false);
  P.Assert(workbench.SourceLines==17&&workbench.TargetLines==16&&!workbench.Following&&workbench.Position==0);
  workbench.Review(Int32.MaxValue);P.Assert(workbench.Following&&workbench.Position>0);
  P.Assert(Math.Abs(workbench.SourceLiveLine-workbench.Midline)<=1&&Math.Abs(workbench.TargetLiveLine-workbench.Midline)<=1);
  records.Add(new ReadPair{Source="Another original without target"});
  workbench.UpdateBoard(records,18,16,false);
  P.Assert(Math.Abs(workbench.SourceLiveLine-workbench.Midline)<=1&&Math.Abs(workbench.TargetLiveLine-workbench.Midline)<=1);
  var pauseTest=new Live{Ready=true};pauseTest.TogglePause();P.Assert(pauseTest.Paused);pauseTest.TogglePause();P.Assert(!pauseTest.Paused);
  P.Assert(apiFields.Parent==null&&fontSize.Parent==targetFont.Parent&&fontSize.Parent.Parent.GetType()==typeof(TableLayoutPanel));
  P.Assert(Icon!=null);Live.TestConnectionHandoff();workbench.TestWrap();
  var longMeeting=new CaptionState();
  for(int n=0;n<300;n++){
   string o="src"+n,t="tgt"+n,r="resp"+n;long start=n*1100;
   longMeeting.Apply(P.Obj("type","input_audio_buffer.speech_started","item_id",o,"audio_start_ms",start,"speaker_id",1));
   longMeeting.Apply(P.Obj("type",P.Src+"completed","item_id",o,"transcript","原文 "+n));
   longMeeting.Apply(P.Obj("type","input_audio_buffer.speech_stopped","item_id",o,"audio_end_ms",start+900));
   longMeeting.Apply(P.Obj("type","conversation.item.created","previous_item_id",o,"item",P.Obj("id",t,"role","assistant")));
   longMeeting.Apply(P.Obj("type","response.text.done","item_id",t,"response_id",r,"text","译文 "+n));
  }
  var oldAndNew=longMeeting.Paragraphs(true);
  P.Assert(oldAndNew.Count==300&&oldAndNew[0].Source=="原文 0"&&oldAndNew[0].Target=="译文 0"&&oldAndNew[299].Source=="原文 299"&&oldAndNew[299].Target=="译文 299");
  using(var q=new BlockingCollection<byte[]>(20)){for(int i=0;i<20;i++)P.Assert(q.TryAdd(new byte[3200]));P.Assert(!q.TryAdd(new byte[3200]));}
  using(var m=new MemoryStream()){var w=new BinaryWriter(m);w.Write(Encoding.ASCII.GetBytes("RIFF"));w.Write(40);w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));w.Write(16);w.Write((ushort)1);w.Write((ushort)1);w.Write(16000);w.Write(32000);w.Write((ushort)2);w.Write((ushort)16);w.Write(Encoding.ASCII.GetBytes("data"));w.Write(4);w.Write(0);w.Flush();m.Position=0;P.Assert(Wav.Header(new BinaryReader(m))==4);}
 }
}