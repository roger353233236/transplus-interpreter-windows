using System;
using System.IO;
using System.Reflection;
using System.Diagnostics;
using System.Drawing;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;
[assembly:AssemblyTitle("TransPlus AI Interpreter Windows Setup")]
[assembly:AssemblyCompany("TransPlus")]
[assembly:AssemblyVersion("0.12.0.0")]
[assembly:AssemblyFileVersion("0.12.0.0")]
class Setup {
 const string AppFile="TransPlusInterpreter.exe", SetupFile="TransPlusSetup.exe";
 const string Display="译加 AI 同传";
 const string RegistryPath=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\TransPlusInterpreter.Windows";
 static string Destination=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","TransPlus Interpreter");
 static string StartMenu=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),Display+".lnk");
 static string Desktop=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),Display+".lnk");
 static string Exe=Application.ExecutablePath;
 static string TempPackage=Path.Combine(Path.GetTempPath(),"TransPlus-0.12-Uninstall.exe");
 [STAThread] static int Main(string[] args){
  Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
  if(args.Length==1&&args[0]=="--self-test")return Test();
  bool remove=args.Length>0&&args[0]=="--uninstall";
  try{
   if(remove)Remove(args);
   else using(var f=new SetupForm()){
    if(f.ShowDialog()!=DialogResult.OK)return 0;
    Install(Destination,StartMenu,f.DesktopShortcut?Desktop:null,true);
    if(MessageBox.Show("译加 AI 同传 0.12 已安装。首次使用时请在「设置」中输入自己的阿里云百炼配置。现在打开软件？",Display,MessageBoxButtons.YesNo,MessageBoxIcon.Information)==DialogResult.Yes)
     Process.Start(new ProcessStartInfo(Path.Combine(Destination,AppFile)){UseShellExecute=true,WorkingDirectory=Destination});
   }
   return 0;
  }catch(IOException){MessageBox.Show("安装或卸载未完成：请关闭正在运行的译加 AI 同传，再重试。",Display,MessageBoxButtons.OK,MessageBoxIcon.Warning);return 1;}
  catch(Exception e){MessageBox.Show("操作未完成（"+e.GetType().Name+"）。请检查当前 Windows 账户是否有写入权限。",Display,MessageBoxButtons.OK,MessageBoxIcon.Warning);return 1;}
 }
 static string Hash(Stream s){using(var h=SHA256.Create())return Convert.ToBase64String(h.ComputeHash(s));}
 static string HashFile(string path){using(var f=File.OpenRead(path))return Hash(f);}
 static string PayloadHash(){using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("TransPlus.Payload"))return Hash(s);}
 static void AtomicCopy(Stream content,string target){
  var stage=target+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{
   using(var f=File.Open(stage,FileMode.CreateNew,FileAccess.Write,FileShare.None)){content.CopyTo(f);f.Flush();}
   if(File.Exists(target)){
    if(HashFile(target)==HashFile(stage))return;
    File.Replace(stage,target,null);
   }else File.Move(stage,target);
  }finally{if(File.Exists(stage))File.Delete(stage);}
 }
 static void Install(string dir,string start,string desk,bool register){
  Directory.CreateDirectory(dir);
  var app=Path.Combine(dir,AppFile);var installer=Path.Combine(dir,SetupFile);
  using(var s=Assembly.GetExecutingAssembly().GetManifestResourceStream("TransPlus.Payload"))AtomicCopy(s,app);
  if(!String.Equals(Exe,installer,StringComparison.OrdinalIgnoreCase))
    using(var s=File.OpenRead(Exe))AtomicCopy(s,installer);
  Shortcut(start,app,false);
  if(desk!=null)Shortcut(desk,app,false);
  if(register) using(var k=Registry.CurrentUser.CreateSubKey(RegistryPath)){
   k.SetValue("DisplayName",Display);k.SetValue("DisplayVersion","0.12");
   k.SetValue("Publisher","TransPlus");k.SetValue("InstallLocation",dir);
   k.SetValue("DisplayIcon",app+",0");k.SetValue("UninstallString","\""+installer+"\" --uninstall");
   k.SetValue("NoModify",1,RegistryValueKind.DWord);k.SetValue("NoRepair",1,RegistryValueKind.DWord);
   k.SetValue("EstimatedSize",(int)((new FileInfo(app).Length+new FileInfo(installer).Length+1023)/1024),RegistryValueKind.DWord);
  }
 }
 static string Shortcut(string link,string target,bool remove){
  object shell=null, raw=null;
  try{
   shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
   dynamic sh=shell;raw=sh.CreateShortcut(link);dynamic sc=raw;
   string existing=sc.TargetPath;
   if(remove){
    if(File.Exists(link)&&String.Equals(existing,target,StringComparison.OrdinalIgnoreCase))File.Delete(link);
    return existing;
   }
   if(File.Exists(link)&&!String.Equals(existing,target,StringComparison.OrdinalIgnoreCase)){
    return existing; // Never overwrite a different app's shortcut.
   }
   sc.TargetPath=target;sc.WorkingDirectory=Path.GetDirectoryName(target);sc.IconLocation=target+",0";
   sc.Description="译加 AI 同传 · Windows";sc.Save();
   return sc.TargetPath;
  }finally{if(raw!=null)Marshal.FinalReleaseComObject(raw);if(shell!=null)Marshal.FinalReleaseComObject(shell);}
 }
 static void Remove(string[] args){
  string installer=Path.Combine(Destination,SetupFile);
  if(String.Equals(Exe,installer,StringComparison.OrdinalIgnoreCase)){
   if(MessageBox.Show("卸载译加 AI 同传？本机设置会保留。",Display,MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
   TempPackage=Path.Combine(Path.GetTempPath(),"TransPlus-Uninstall-"+Guid.NewGuid().ToString("N")+".exe");
   File.Copy(Exe,TempPackage,false);
   Process.Start(new ProcessStartInfo(TempPackage,"--uninstall wait-"+Process.GetCurrentProcess().Id){UseShellExecute=true});
   return;
  }
  if(args.Length!=2||!Exe.StartsWith(Path.GetTempPath(),StringComparison.OrdinalIgnoreCase)||!Path.GetFileName(Exe).StartsWith("TransPlus-Uninstall-",StringComparison.Ordinal))return;
  int id;if(!args[1].StartsWith("wait-")||!Int32.TryParse(args[1].Substring(5),out id))return;
  try{using(var old=Process.GetProcessById(id)){if(!String.Equals(old.MainModule.FileName,installer,StringComparison.OrdinalIgnoreCase)||!old.WaitForExit(5000))return;}}catch(ArgumentException){}
  string app=Path.Combine(Destination,AppFile);
  if(!File.Exists(installer)||HashFile(installer)!=HashFile(Exe))return;
  if(File.Exists(app)){if(HashFile(app)!=PayloadHash())return;File.Delete(app);}
  Shortcut(StartMenu,app,true);Shortcut(Desktop,app,true);
  using(var r=Registry.CurrentUser.OpenSubKey(RegistryPath))
  {if(r!=null&&!String.Equals(r.GetValue("InstallLocation","") as string,Destination,StringComparison.OrdinalIgnoreCase))return;}
  Registry.CurrentUser.DeleteSubKey(RegistryPath,false);
  File.Delete(installer);
  if(Directory.Exists(Destination)&&Directory.GetFileSystemEntries(Destination).Length==0)Directory.Delete(Destination);
  MessageBox.Show("译加 AI 同传已卸载。本机设置未删除。",Display,MessageBoxButtons.OK,MessageBoxIcon.Information);
 }
 static int Test(){
  var root=Path.Combine(Path.GetTempPath(),"TransPlus-Setup-Test-"+Guid.NewGuid().ToString("N"));
  var appDir=Path.Combine(root,"Program");var start=Path.Combine(root,"Start.lnk");var desktop=Path.Combine(root,"Desktop.lnk");
  var app=Path.Combine(appDir,AppFile);var setup=Path.Combine(appDir,SetupFile);
  var log=Path.Combine(Path.GetDirectoryName(Exe),"setup-self-test.log");
  try{
   Directory.CreateDirectory(root);Install(appDir,start,desktop,false);Install(appDir,start,desktop,false);
   bool ok=HashFile(app)==PayloadHash()&&HashFile(setup)==HashFile(Exe)&&FileVersionInfo.GetVersionInfo(app).FileVersion.StartsWith("0.12")&&Shortcut(start,app,false)==app&&Icon.ExtractAssociatedIcon(app)!=null;
   if(!ok)throw new Exception("Payload, icon or shortcut mismatch");
   Shortcut(start,app,true);Shortcut(desktop,app,true);if(File.Exists(start)||File.Exists(desktop))throw new Exception("Shortcut cleanup mismatch");
   File.WriteAllText(log,"PASS: isolated per-user install and repeat install, exact 0.12 payload hash, branded icon, shortcuts and shortcut cleanup. No production settings, registry changes, audio or API.",Encoding.UTF8);return 0;
  }catch(Exception e){File.WriteAllText(log,e.ToString(),Encoding.UTF8);return 1;}
  finally{if(File.Exists(start))File.Delete(start);if(File.Exists(desktop))File.Delete(desktop);if(File.Exists(app))File.Delete(app);if(File.Exists(setup))File.Delete(setup);if(Directory.Exists(appDir)&&Directory.GetFileSystemEntries(appDir).Length==0)Directory.Delete(appDir);if(Directory.Exists(root)&&Directory.GetFileSystemEntries(root).Length==0)Directory.Delete(root);}
 }
 class SetupForm:Form{
  readonly CheckBox check=new CheckBox{Text="创建桌面快捷方式",Checked=true,AutoSize=true,Location=new Point(22,160)};
  public bool DesktopShortcut{get{return check.Checked;}}
  public SetupForm(){
   Text="安装 · 译加 AI 同传 Windows 0.12";StartPosition=FormStartPosition.CenterScreen;ClientSize=new Size(510,255);
   FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;Font=new Font("Microsoft YaHei UI",10);
   Icon=Icon.ExtractAssociatedIcon(Exe);BackColor=Color.White;
   Controls.Add(new Label{Text="安装译加 AI 同传",Font=new Font(Font.FontFamily,19,FontStyle.Bold),Location=new Point(20,18),AutoSize=true,ForeColor=Color.FromArgb(20,76,147)});
   Controls.Add(new Label{Text="Windows 0.12 · 千问 LiveTranslate 3.8\r\n安装到当前 Windows 账户，不需要管理员权限。\r\n安装过程不联网。开始同传时，所选音源才会发送给阿里云百炼。",Location=new Point(22,68),Size=new Size(467,76)});
   Controls.Add(check);
   var yes=new Button{Text="安装",Size=new Size(90,34),Location=new Point(303,202),DialogResult=DialogResult.OK};
   var no=new Button{Text="取消",Size=new Size(90,34),Location=new Point(399,202),DialogResult=DialogResult.Cancel};
   Controls.Add(yes);Controls.Add(no);AcceptButton=yes;CancelButton=no;
  }
 }
}