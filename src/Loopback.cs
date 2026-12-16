using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Threading;
class Loopback {
 [ComImport,Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator {}
 [ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface Devices {
  void EnumAudioEndpoints(int flow,int state,out IntPtr collection);
  void GetDefaultAudioEndpoint(int flow,int role,out Device device);
 }
 [ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface Device {
  void Activate(ref Guid iid,int cls,IntPtr pars,[MarshalAs(UnmanagedType.IUnknown)] out object obj);
 }
 [ComImport,Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface Audio {
  void Initialize(int share,uint flags,long buffer,long interval,IntPtr fmt,IntPtr guid);
  void GetBufferSize(out uint n);void GetStreamLatency(out long n);void GetCurrentPadding(out uint n);
  [PreserveSig] int IsFormatSupported(int share,IntPtr fmt,out IntPtr closest);
  void GetMixFormat(out IntPtr f);void GetDevicePeriod(out long def,out long min);
  void Start();void Stop();void Reset();void SetEventHandle(IntPtr e);
  void GetService(ref Guid iid,[MarshalAs(UnmanagedType.IUnknown)]out object obj);
 }
 [ComImport,Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface Capture {
  void GetBuffer(out IntPtr data,out uint frames,out uint flags,out ulong pos,out ulong clock);
  void ReleaseBuffer(uint n);void GetNextPacketSize(out uint n);
 }
 static void Release(object o){if(o!=null)Marshal.ReleaseComObject(o);}
 public static void Read(BlockingCollection<byte[]> q,CancellationToken stop,bool probe=false,Func<bool> paused=null) {
  Devices en=null;Device dev=null;Audio a=null;Capture c=null;IntPtr fmt=IntPtr.Zero;bool started=false;
  try{
   en=(Devices)new Enumerator();en.GetDefaultAudioEndpoint(0,1,out dev);Guid id=typeof(Audio).GUID;object o;dev.Activate(ref id,23,IntPtr.Zero,out o);a=(Audio)o;a.GetMixFormat(out fmt);
   int tag=(ushort)Marshal.ReadInt16(fmt), channels=(ushort)Marshal.ReadInt16(fmt,2), hz=Marshal.ReadInt32(fmt,4), align=(ushort)Marshal.ReadInt16(fmt,12), bits=(ushort)Marshal.ReadInt16(fmt,14);
   if(tag==65534&&(ushort)Marshal.ReadInt16(fmt,16)>=22){var subtype=(Guid)Marshal.PtrToStructure(IntPtr.Add(fmt,24),typeof(Guid));
    if(subtype==new Guid("00000001-0000-0010-8000-00AA00389B71"))tag=1;else if(subtype==new Guid("00000003-0000-0010-8000-00AA00389B71"))tag=3;}
   if(channels<1||channels>32||hz<16000||hz>384000||align!=channels*(bits/8)||!(tag==3&&bits==32||tag==1&&(bits==16||bits==24||bits==32)))throw new Exception("当前扬声器的音频格式不支持；请改用默认输出设备、麦克风或 WAV。");
   a.Initialize(0,0x20000,2000000,0,fmt,IntPtr.Zero);id=typeof(Capture).GUID;a.GetService(ref id,out o);c=(Capture)o;
   if(probe)return;
   a.Start();started=true;
   int width=bits/8,phase=0,di=0;double sum=0;var dst=new byte[3200];byte[] bytes=new byte[0];
   while(!stop.IsCancellationRequested){
    uint n;c.GetNextPacketSize(out n);if(n==0){stop.WaitHandle.WaitOne(10);continue;}
    IntPtr b;uint frames,flags;ulong p,t;c.GetBuffer(out b,out frames,out flags,out p,out t);if(frames==0)continue;
    try{
     if(paused!=null&&paused()){phase=0;di=0;sum=0;continue;}
     int len=checked((int)frames*align);
     if((flags&2)==0){if(bytes.Length<len)bytes=new byte[len];Marshal.Copy(b,bytes,0,len);}
     for(int i=0;i<frames;i++){
      double v=0;
      if((flags&2)==0){for(int j=0;j<channels;j++){
       int k=i*align+j*width;
       if(tag==3){double x=BitConverter.ToSingle(bytes,k);v+=Double.IsNaN(x)||Double.IsInfinity(x)?0:x;}
       else if(bits==16)v+=BitConverter.ToInt16(bytes,k)/32768.0;
       else if(bits==24)v+=((bytes[k]|bytes[k+1]<<8|bytes[k+2]<<16)<<8>>8)/8388608.0;
       else v+=BitConverter.ToInt32(bytes,k)/2147483648.0;
      }v/=channels;}
      int used=Math.Min(16000,hz-phase);sum+=used*v;phase+=used;
      if(phase==hz){short x=(short)Math.Max(-32768,Math.Min(32767,Math.Round(sum*32768/hz)));dst[di++]=(byte)x;dst[di++]=(byte)(x>>8);
       if(di==dst.Length){if(!q.TryAdd(dst))throw new Exception("电脑声音发送积压，已停止；请检查网络后重试。");dst=new byte[3200];di=0;}
       phase=16000-used;sum=phase*v;
      }
     }
    }finally{c.ReleaseBuffer(frames);}
   }
  }catch(COMException ex){throw new Exception("无法采集 Windows 默认扬声器（0x"+ex.ErrorCode.ToString("X8")+"）。请检查声音输出设备，或改用麦克风。");}
  finally{if(started)try{a.Stop();}catch{} Release(c);Release(a);Release(dev);Release(en);if(fmt!=IntPtr.Zero)Marshal.FreeCoTaskMem(fmt);}
 }
}