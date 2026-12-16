using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
class ReadPair {
 public string Source="",Target="";
}
class InterpreterBoard:Control {
 class Row {
  public List<string> L,R;public int Y,H;
 }
 readonly VScrollBar scroll=new VScrollBar{Dock=DockStyle.Right,TabStop=false};
 readonly List<Row> rows=new List<Row>();
 readonly Dictionary<string,List<string>> wrapCache=new Dictionary<string,List<string>>();
 readonly HashSet<string> usedLayouts=new HashSet<string>();
 readonly Dictionary<string,float> fitCache=new Dictionary<string,float>();
 static readonly TextFormatFlags MeasureFlags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.NoClipping;
 Font lf,rf; int sl=24,tl=20,lheight,rheight,lw,rw,offset,content,range,ln,rn;
 int liveLeft,liveRight,lastLeft,lastRight,reviewLeft,reviewRight;
 bool follow=true, syncing,rtl; List<ReadPair> pairs=new List<ReadPair>();
 public event EventHandler FollowChanged;
 public bool Following{get{return follow;}}
 public int Position{get{return offset;}}
 int LeftOffset{get{return follow?liveLeft:Math.Max(0,offset+reviewLeft);}}
 int RightOffset{get{return follow?liveRight:Math.Max(0,offset+reviewRight);}}
 public int Midline{get{return Header+Math.Max(1,Height-Header)/2;}}
 public int SourceLiveLine{get{return Header+lastLeft-LeftOffset;}}
 public int TargetLiveLine{get{return Header+lastRight-RightOffset;}}
 public int SourcePaneWidth{get{return lw;}} public int TargetPaneWidth{get{return rw;}} public int SourceLines{get{return ln;}} public int TargetLines{get{return rn;}}
 readonly Color text=Color.FromArgb(21,31,49),translated=Color.FromArgb(19,71,145),history=Color.FromArgb(102,113,130),historyTranslated=Color.FromArgb(100,116,143);
 public Color LineColor(bool target,int ix){return ix>=Math.Max(0,(target?rn:ln)-3)?(target?translated:text):(target?historyTranslated:history);}
 const int Header=43, Gutter=34, Inset=22;
 public InterpreterBoard(){
  SetStyle(ControlStyles.UserPaint|ControlStyles.ResizeRedraw|ControlStyles.OptimizedDoubleBuffer|ControlStyles.AllPaintingInWmPaint|ControlStyles.Selectable,true);
  TabStop=true;BackColor=Color.White;Controls.Add(scroll);scroll.Visible=false;
  scroll.Scroll+=(s,e)=>{if(!syncing)Review(e.NewValue);};
  MeasureFonts();
 }
 void MeasureFonts(){
  if(lf!=null)lf.Dispose();if(rf!=null)rf.Dispose();
  lf=new Font("Microsoft YaHei UI",sl);rf=new Font("Microsoft YaHei UI",tl);
  lheight=TextRenderer.MeasureText("英Ab",lf).Height+6;rheight=TextRenderer.MeasureText("英Ab",rf).Height+6;
  wrapCache.Clear();fitCache.Clear();
 }
 protected override void Dispose(bool disposing){if(disposing){if(lf!=null)lf.Dispose();if(rf!=null)rf.Dispose();}base.Dispose(disposing);}
 public void UpdateBoard(List<ReadPair> values,int sourceSize,int targetSize,bool arabic){
  if(sl!=sourceSize||tl!=targetSize){sl=sourceSize;tl=targetSize;MeasureFonts();}
  rtl=arabic;pairs=values;Reflow();
 }
 public void ReturnLive(){follow=true;Reflow();if(FollowChanged!=null)FollowChanged(this,EventArgs.Empty);}
 public void Review(int pos){if(range>0&&pos>=range){ReturnLive();return;}
  if(follow){reviewLeft=liveLeft-offset;reviewRight=liveRight-offset;}
  follow=false;offset=Math.Max(0,Math.Min(pos,range));Sync();Invalidate();if(FollowChanged!=null)FollowChanged(this,EventArgs.Empty);}
 protected override void OnResize(EventArgs e){base.OnResize(e);if(lf!=null)Reflow();}
 protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);Focus();}
 protected override void OnMouseWheel(MouseEventArgs e){base.OnMouseWheel(e);if(range>0)Review(offset-e.Delta*lheight/40);}
 protected override bool IsInputKey(Keys k){return k==Keys.Up||k==Keys.Down||k==Keys.PageUp||k==Keys.PageDown||k==Keys.Home||k==Keys.End||base.IsInputKey(k);}
 protected override void OnKeyDown(KeyEventArgs e){
  switch(e.KeyCode){case Keys.Up:Review(offset-lheight);break;case Keys.Down:Review(offset+lheight);break;case Keys.PageUp:Review(offset-Height+Header);break;case Keys.PageDown:Review(offset+Height-Header);break;case Keys.Home:Review(0);break;case Keys.End:ReturnLive();break;default:base.OnKeyDown(e);return;}
  e.Handled=true;
 }
 void Sync(){
  syncing=true;try{
   scroll.Visible=range>0;scroll.LargeChange=Math.Max(1,Height-Header);
   scroll.SmallChange=lheight;scroll.Maximum=range+scroll.LargeChange-1;scroll.Value=offset;
  }finally{syncing=false;}
 }
 void Reflow(){
  int w=Math.Max(100,Width-scroll.Width-Inset*2-Gutter);lw=w/2;rw=w-lw;
  usedLayouts.Clear();
  rows.Clear();int view=Math.Max(1,Height-Header),anchor=view/2;
  content=12;ln=rn=0;lastLeft=lastRight=-1;
  foreach(var p in pairs){
   var l=Wrap(p.Source,lf,lw);var r=Wrap(p.Target,rf,rw);
   if(l.Count+r.Count==0)continue;
   var row=new Row{L=l,R=r,Y=content,H=Math.Max(l.Count*lheight,r.Count*rheight)+Math.Max(lheight,rheight)};
   rows.Add(row);
   if(l.Count>0)lastLeft=row.Y+l.Count*lheight-lheight/2;
   if(r.Count>0)lastRight=row.Y+r.Count*rheight-rheight/2;
   content+=row.H;ln+=l.Count;rn+=r.Count;
  }
  foreach(string k in wrapCache.Keys.Where(k=>!usedLayouts.Contains(k)).ToArray())wrapCache.Remove(k);
  if(fitCache.Count>256)fitCache.Clear();
  liveLeft=Math.Max(0,lastLeft-anchor);liveRight=Math.Max(0,lastRight-anchor);
  int followOffset=Math.Max(liveLeft,liveRight);
  range=Math.Max(followOffset,Math.Max(0,content-view));
  offset=follow?followOffset:Math.Max(0,Math.Min(offset,range));
  Sync();Invalidate();
 }
 List<string> Wrap(string s,Font f,int width){
  if(String.IsNullOrWhiteSpace(s))return new List<string>();
  string key=width.ToString()+"/"+f.Size.ToString()+"/"+s;
  usedLayouts.Add(key);List<string> v;if(wrapCache.TryGetValue(key,out v))return v;
  v=new List<string>();
  foreach(var chunk in s.Replace("\r","").Split('\n')){
   if(chunk.Length==0)continue;
   int[] ix=StringInfo.ParseCombiningCharacters(chunk);int i=0;
   while(i<ix.Length){
    int lo=i+1,hi=Math.Min(ix.Length,i+Math.Max(140,width/3)),fit=i+1;
    while(lo<=hi){int m=(lo+hi)/2;int end=m==ix.Length?chunk.Length:ix[m];string part=chunk.Substring(ix[i],end-ix[i]);if(WidthOf(part,f)<=width){fit=m;lo=m+1;}else hi=m-1;}
    int br=fit;
    while(br>i&&!CanBreak(chunk,ix,br))br--;
    if(br==i){br=fit+1;while(br<ix.Length&&!CanBreak(chunk,ix,br))br++;}
    int upto=br==ix.Length?chunk.Length:ix[br];string line=chunk.Substring(ix[i],upto-ix[i]).Trim();
    if(line.Length>0)v.Add(line);
    i=br;
    while(i<ix.Length&&Char.IsWhiteSpace(chunk[ix[i]]))i++;
   }
  }
  wrapCache[key]=v;return v;
 }
 static int WidthOf(string s,Font f){return TextRenderer.MeasureText(s,f,new Size(32767,32767),MeasureFlags).Width;}
 const string NoStart=".,!?;:%)]}。，、；：！？％）】》〉」』〕〗〙〛…»”’";
 const string NoEnd="([{（【《〈「『〔〖〘〚«“‘";
 const string Connectors=".'’·-_‐‑";
 static bool Cjk(char c){return c>=0x2e80&&c<=0x9fff||c>=0xac00&&c<=0xd7ff||c>=0xf900&&c<=0xfaff;}
 static bool CanBreak(string s,int[] ix,int at){
  if(at>=ix.Length)return true;if(at<=0)return false;
  int i=at-1,j=at;
  while(i>=0&&Char.IsWhiteSpace(s[ix[i]]))i--;
  while(j<ix.Length&&Char.IsWhiteSpace(s[ix[j]]))j++;
  if(i<0||j>=ix.Length)return true;
  char left=s[ix[i]],right=s[ix[j]];
  if(NoStart.IndexOf(right)>=0||NoEnd.IndexOf(left)>=0)return false;
  if(i!=at-1||j!=at)return true;
  if(Cjk(left)||Cjk(right))return true;
  if(Char.IsLetterOrDigit(left)&&Char.IsLetterOrDigit(right))return false;
  if(Connectors.IndexOf(right)>=0&&j+1<ix.Length&&Char.IsLetterOrDigit(left)&&Char.IsLetterOrDigit(s[ix[j+1]]))return false;
  if(Connectors.IndexOf(left)>=0&&i>0&&Char.IsLetterOrDigit(s[ix[i-1]])&&Char.IsLetterOrDigit(right))return false;
  return true;
 }
 public void TestWrap(){
  int width=WidthOf("worldwide.",lf)+2;
  var latin=Wrap("Alpha worldwide. Hello.",lf,width);
  P.Assert(latin.Contains("worldwide.")&&!latin.Any(x=>x.StartsWith(".")));
  var oversized=Wrap("Extraordinaryword.",lf,25);P.Assert(oversized.Count==1&&oversized[0]=="Extraordinaryword.");
  int han=WidthOf("你好",lf)+1;var chinese=Wrap("你好。世界",lf,han);
  P.Assert(chinese.Count>1&&!chinese.Any(x=>x.StartsWith("。"))&&String.Join("",chinese)=="你好。世界");
  UpdateBoard(new List<ReadPair>{new ReadPair{Source="One",Target="一"},new ReadPair{Source="Two",Target="二"}},18,16,false);
  P.Assert(rows.Count==2&&rows[1].Y-rows[0].Y==2*Math.Max(lheight,rheight));
 }
 static bool Rtl(string s){foreach(char c in s){if(c>=0x0590&&c<=0x08FF)return true;if(Char.IsLetter(c))return false;}return false;}
 protected override void OnPaint(PaintEventArgs e){
  base.OnPaint(e);if(lf==null)return;
  var g=e.Graphics;int rx=Inset+lw+Gutter, ruleX=Inset+lw+Gutter/2;
  using(var p=new Pen(Color.FromArgb(230,236,244))){g.DrawLine(p,ruleX,9,ruleX,Height-8);g.DrawLine(p,Inset,Header-1,rx+rw,Header-1);}
  TextRenderer.DrawText(g,"原文",Font,new Point(Inset,12),text,TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
  TextRenderer.DrawText(g,"译文",Font,new Point(rx,12),translated,TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
  if(rows.Count==0){TextRenderer.DrawText(g,"开始同传后，原文和译文会在这里按段对齐。",Font,new Point(Inset,Header+19),history,TextFormatFlags.NoPrefix);return;}
  var state=g.Save();g.SetClip(new Rectangle(0,Header,Width,Math.Max(0,Height-Header)),System.Drawing.Drawing2D.CombineMode.Intersect);
  int li=0,ri=0;
  foreach(var row in rows){
   int ly=Header+row.Y-LeftOffset,ry=Header+row.Y-RightOffset;
   if(ly+row.L.Count*lheight>Header&&ly<Height)DrawLane(g,row.L,li,false,Inset,ly,lw,lheight,lf);
   if(ry+row.R.Count*rheight>Header&&ry<Height)DrawLane(g,row.R,ri,true,rx,ry,rw,rheight,rf);
   li+=row.L.Count;ri+=row.R.Count;
  }
  g.Restore(state);
 }
 void DrawLane(Graphics g,List<string> list,int baseline,bool target,int x,int y,int width,int stride,Font font){
  for(int i=0;i<list.Count;i++){
   int top=y+i*stride;if(top+stride<=Header||top>=Height)continue;
   bool isRtl=Rtl(list[i]);
   var flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.PreserveGraphicsClipping;
   if(isRtl)flags|=TextFormatFlags.RightToLeft|TextFormatFlags.Right;
   float size=font.Size;
   string fitKey=width+"/"+font.Size+"/"+list[i];float found;
   if(!fitCache.TryGetValue(fitKey,out found)){
    int measured=WidthOf(list[i],font);
    found=measured>width?Math.Max(1f,font.Size*(width-1)/measured):font.Size;
    fitCache[fitKey]=found;
   }
   if(found<size){using(var f=new Font(font.FontFamily,found))TextRenderer.DrawText(g,list[i],f,new Rectangle(x,top,width,stride),LineColor(target,baseline+i),flags);}
   else TextRenderer.DrawText(g,list[i],font,new Rectangle(x,top,width,stride),LineColor(target,baseline+i),flags);
  }
 }
}