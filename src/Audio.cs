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

class WaveIn {
 [StructLayout(LayoutKind.Sequential,Pack=2)] struct F{public ushort Format,Channels;public uint Rate,Bytes;public ushort Align,Bits,Extra;}
 [StructLayout(LayoutKind.Sequential)] struct H{public IntPtr Data;public uint Len,Recorded;public IntPtr User;public uint Flags,Loops;public IntPtr Next,Reserved;}
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Caps {public ushort Mid,Pid;public uint Ver;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name; public uint Formats;public ushort Channels,Reserved;}
 [DllImport("winmm.dll")]static extern uint waveInGetNumDevs();
 [DllImport("winmm.dll",CharSet=CharSet.Unicode)]static extern uint waveInGetDevCaps(UIntPtr i,out Caps c,uint n);
 [DllImport("winmm.dll")]static extern uint waveInOpen(out IntPtr h,uint dev,ref F f,IntPtr a,IntPtr b,uint flags);
 [DllImport("winmm.dll")]static extern uint waveInPrepareHeader(IntPtr h,IntPtr p,uint s);
 [DllImport("winmm.dll")]static extern uint waveInUnprepareHeader(IntPtr h,IntPtr p,uint s);
 [DllImport("winmm.dll")]static extern uint waveInAddBuffer(IntPtr h,IntPtr p,uint s);
 [DllImport("winmm.dll")]static extern uint waveInStart(IntPtr h);
 [DllImport("winmm.dll")]static extern uint waveInReset(IntPtr h);
 [DllImport("winmm.dll")]static extern uint waveInClose(IntPtr h);
 public class Dev{public int Id;public string Name;public override string ToString(){return Name;}}
 public static List<Dev> Devices(){var list=new List<Dev>{new Dev{Id=-1,Name="默认麦克风 / 录音设备"}};for(uint i=0;i<waveInGetNumDevs();i++){Caps c;if(waveInGetDevCaps((UIntPtr)i,out c,(uint)Marshal.SizeOf(typeof(Caps)))==0)list.Add(new Dev{Id=(int)i,Name=c.Name});}return list;}
 static void Check(uint code){if(code!=0)throw new Exception("无法使用所选录音设备（Windows "+code+"）。请检查设备和麦克风权限。");}
 public static void Read(int dev,BlockingCollection<byte[]> q,CancellationToken stop,Func<bool> paused=null){
  var f=new F{Format=1,Channels=1,Rate=16000,Bytes=32000,Align=2,Bits=16};IntPtr h;Check(waveInOpen(out h,unchecked((uint)dev),ref f,IntPtr.Zero,IntPtr.Zero,0));
  var hs=new IntPtr[6];var data=new IntPtr[6];var prepared=new bool[6];uint s=(uint)Marshal.SizeOf(typeof(H));
  try{for(int i=0;i<hs.Length;i++){hs[i]=Marshal.AllocHGlobal((int)s);data[i]=Marshal.AllocHGlobal(3200);Marshal.StructureToPtr(new H{Data=data[i],Len=3200},hs[i],false);Check(waveInPrepareHeader(h,hs[i],s));prepared[i]=true;Check(waveInAddBuffer(h,hs[i],s));}
   Check(waveInStart(h));int next=0;
   while(!stop.IsCancellationRequested){var buf=(H)Marshal.PtrToStructure(hs[next],typeof(H));
    if((buf.Flags&1)==0){stop.WaitHandle.WaitOne(10);continue;}
    if((paused==null||!paused())&&buf.Recorded>0&&buf.Recorded<=3200){var b=new byte[buf.Recorded];Marshal.Copy(buf.Data,b,0,b.Length);if(!q.TryAdd(b))throw new Exception("音频积压超过约 2 秒，已停止采音，避免字幕越拖越晚。");}
    Check(waveInAddBuffer(h,hs[next],s));next=(next+1)%hs.Length;
   }
  }finally{waveInReset(h);for(int i=0;i<hs.Length;i++){if(prepared[i])waveInUnprepareHeader(h,hs[i],s);if(hs[i]!=IntPtr.Zero)Marshal.FreeHGlobal(hs[i]);if(data[i]!=IntPtr.Zero)Marshal.FreeHGlobal(data[i]);}waveInClose(h);}
 }
}
class Wav{
 public static long Header(BinaryReader r){
  var s=r.BaseStream;var bad="请选择 16 kHz、单声道、16 位 PCM 的 WAV 文件。";
  if(s.Length<44||new string(r.ReadChars(4))!="RIFF")throw new Exception(bad);
  r.ReadUInt32();if(new string(r.ReadChars(4))!="WAVE")throw new Exception(bad);
  bool ok=false;
  while(s.Position+8<=s.Length){var chunk=new string(r.ReadChars(4));var n=r.ReadUInt32();long p=s.Position;if(n>s.Length-p)break;
   if(chunk=="fmt "&&n>=16){ok=r.ReadUInt16()==1;var ch=r.ReadUInt16();var hz=r.ReadUInt32();r.ReadUInt32();var al=r.ReadUInt16();var bits=r.ReadUInt16();ok=ok&&ch==1&&hz==16000&&al==2&&bits==16;}
   if(chunk=="data"&&ok&&n>0&&n%2==0)return n;
   s.Position=p+n+(n%2);
  }throw new Exception(bad);
 }
 public static void Read(string file,BlockingCollection<byte[]> q,CancellationToken stop,Func<bool> paused=null){
  using(var r=new BinaryReader(File.OpenRead(file))){long rem=Header(r);var w=System.Diagnostics.Stopwatch.StartNew();long sent=0;while(rem>0&&!stop.IsCancellationRequested){
   if(paused!=null&&paused()){
    w.Stop();while(paused()&&!stop.IsCancellationRequested)stop.WaitHandle.WaitOne(30);w.Start();
    if(stop.IsCancellationRequested)break;
   }
   var b=r.ReadBytes((int)Math.Min(rem,3200));if(b.Length==0)throw new Exception("WAV 文件读取中断。");if(!q.TryAdd(b))throw new Exception("音频积压超过约 2 秒，已停止发送。");rem-=b.Length;sent+=b.Length;
   int delay=(int)Math.Max(0,sent/32-w.ElapsedMilliseconds);if(delay>0)stop.WaitHandle.WaitOne(delay);
  }}
 }
}