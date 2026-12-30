
using System;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Net.NetworkInformation;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Markup;
using System.Windows.Threading;
using Path=System.IO.Path;

[assembly: AssemblyVersion("1.3.0.0")]
[assembly: AssemblyFileVersion("1.3.0.0")]
partial class LumaCast {
 static Stream Asset(string name) {return Assembly.GetExecutingAssembly().GetManifestResourceStream(name);}
#if INSTALLED
 static readonly string root=AppDomain.CurrentDomain.BaseDirectory;
#else
 static readonly string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LumaCast");
#endif
 static string Hash(Stream stream) {
    using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
 }
 static string Extract(){
#if INSTALLED
    string dir=Path.Combine(root,"Engine");
#else
    string id;
    using(var f=Asset("files.lst")) id=Hash(f).Substring(0,12);
    string dir=Path.Combine(root,id);
    Directory.CreateDirectory(root);
    if(!Directory.Exists(dir)){
        string temp=dir+"-"+Guid.NewGuid().ToString("N");
        Directory.CreateDirectory(temp);
        using(var archive=new ZipArchive(Asset("engine.zip"),ZipArchiveMode.Read)){
           foreach(var entry in archive.Entries){
             var file=Path.GetFullPath(Path.Combine(temp,entry.FullName));
             if(!file.StartsWith(temp+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException();
             Directory.CreateDirectory(Path.GetDirectoryName(file));
             if(entry.Name.Length==0)continue;
             using(var output=File.Open(file,FileMode.CreateNew,FileAccess.Write))
             using(var input=entry.Open())input.CopyTo(output);
           }
        }
        Directory.Move(temp,dir);
    }
#endif
    using(var sr=new StreamReader(Asset("files.lst"))){
       string s;
       while((s=sr.ReadLine())!=null){
          var path=Path.Combine(dir,s.Substring(65));
          using(var f=File.OpenRead(path))if(Hash(f)!=s.Substring(0,64))throw new InvalidDataException("Проверьте файлы в "+dir);
       }
    }
    return dir;
 }
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern IntPtr CreateJobObject(IntPtr sa,string name);
 [DllImport("kernel32.dll")] static extern bool SetInformationJobObject(IntPtr job,int type,IntPtr data,uint size);
 [DllImport("kernel32.dll")] static extern bool AssignProcessToJobObject(IntPtr job,IntPtr process);
 [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
 static IntPtr Job(){
    IntPtr job=CreateJobObject(IntPtr.Zero,null);
    // JOBOBJECT_EXTENDED_LIMIT_INFORMATION, x64, KILL_ON_JOB_CLOSE
    IntPtr data=Marshal.AllocHGlobal(144);
    try{
       Marshal.Copy(new byte[144],0,data,144);
       Marshal.WriteInt32(data,16,0x2000);
       if(job!=IntPtr.Zero && SetInformationJobObject(job,9,data,144))return job;
       if(job!=IntPtr.Zero)CloseHandle(job);
       return IntPtr.Zero;
    }finally{Marshal.FreeHGlobal(data);}
 }
 class Net {
   public string Name, Ip, Mac;
   public int Index,Score;
   public override string ToString(){return Name+"   "+Ip;}
 }
 static Net[] Networks(){
    var list=new System.Collections.Generic.List<Net>();
    foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()){
      try{
        if(nic.OperationalStatus!=OperationalStatus.Up || !nic.Supports(NetworkInterfaceComponent.IPv4))continue;
        var props=nic.GetIPProperties();
        var info=props.GetIPv4Properties();
        var bytes=nic.GetPhysicalAddress().GetAddressBytes();
        var mac=bytes.Length==6?BitConverter.ToString(bytes).Replace("-",":"):"";
        int score=nic.NetworkInterfaceType==NetworkInterfaceType.Wireless80211?30:0;
        if(props.GatewayAddresses.Any(g=>g.Address.AddressFamily==AddressFamily.InterNetwork))score+=20;
        if(Regex.IsMatch(nic.Name+" "+nic.Description,@"vpn|virtual|виртуал|vmware|hyper-v|tun\d|tap-|tailscale|zerotier|radmin|wireguard|porthole|hamachi|loopback|bluetooth",RegexOptions.IgnoreCase))score-=100;
        foreach(var addr in props.UnicastAddresses){
          if(addr.Address.AddressFamily!=AddressFamily.InterNetwork)continue;
          var b=addr.Address.GetAddressBytes();
          if(b[0]!=10 && !(b[0]==192&&b[1]==168) && !(b[0]==172&&b[1]>=16&&b[1]<=31))continue;
          list.Add(new Net{Name=nic.NetworkInterfaceType==NetworkInterfaceType.Wireless80211?"Wi-Fi":nic.Name,
                           Ip=addr.Address.ToString(),Index=info.Index,Score=score,Mac=mac});
        }
      }catch(NetworkInformationException){}
    }
    return list.OrderByDescending(n=>n.Score).ToArray();
 }
 Window w;
 Process engine;
 IntPtr job;
 Net network;
 string dir;
 bool active,closing,live,testing;
 string testDir;
 int generation;
 DispatcherTimer pinTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(90)};
 T Get<T>(string name) where T:class{return w.FindName(name) as T;}
 Button B(string name){return Get<Button>(name);}
 TextBlock T(string name){return Get<TextBlock>(name);}
 ToggleButton Toggle(string name){return Get<ToggleButton>(name);}
 void TraceTest(string msg){
    if(testing)File.AppendAllText(Path.Combine(testDir,"check.txt"),msg+Environment.NewLine);
 }
 void State(string msg,string hex){
    T("status").Text=msg;
    Get<System.Windows.Shapes.Ellipse>("led").Fill=(SolidColorBrush)new BrushConverter().ConvertFromString(hex);
    TraceTest(msg);
 }
 string receiverName="";
 readonly DispatcherTimer approvalTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(85)};
 readonly Stopwatch pendingTime=new Stopwatch();
 int pendingId,answeredId;
 static string NewReceiverName(bool test){
    var bytes=new byte[4];
    using(var rng=RandomNumberGenerator.Create())rng.GetBytes(bytes);
    return (test?"LumaCastCheck ":"LumaCast ")+(1000+BitConverter.ToUInt32(bytes,0)%9000);
 }
 void ReceiverLabel(){
    Message("");
    T("hint").Visibility=Visibility.Collapsed;
    T("receiverLabel").Text=receiverName;
    T("receiverLabel").Visibility=Visibility.Visible;
    T("codeIcon").Text="\uE7F4";
 }
 string ClientField(int offset){
    var bytes=new byte[200];
    rotationValue.ReadArray(offset,bytes,0,bytes.Length);
    var raw=Encoding.UTF8.GetString(bytes).Split('\0')[0];
    return Regex.Replace(raw,@"[\p{Cc}\p{Cf}\p{Zl}\p{Zp}]","").Trim();
 }
 void DisplayRequest(int id,string device){
    ReceiverLabel();
    pendingId=id;
    pendingTime.Restart();
    State("Запрос на подключение","#FFAE72");
    T("heading").Text="Подключить iPhone?";
    T("sub").Text="Сверьте номер в списке «Повтор экрана». Подтвердите, только если вы выбрали этот ПК.";
    Get<StackPanel>("steps").Visibility=Visibility.Collapsed;
    T("sender").Text=device;
    T("sender").ToolTip=device;
    Get<StackPanel>("joinPanel").Visibility=Visibility.Visible;
    B("confirm").IsEnabled=false;
    UpdateCountdown();
    if(!testing){
       if(w.WindowState==WindowState.Minimized)w.WindowState=WindowState.Normal;
       w.Activate();
    }
 }
 void UpdateCountdown(){
    int seconds=Math.Max(0,15-(int)pendingTime.Elapsed.TotalSeconds);
    T("remaining").Text="Автоматический отказ через "+seconds+" с";
    B("confirm").IsEnabled=seconds>0 && pendingTime.ElapsedMilliseconds>=350;
 }
 void PollApproval(){
    if(!active||closing||android)return;
    int id=rotationValue.ReadInt32(4);
    if(pendingId!=0 && pendingId!=id){
       if(!live){Normal();State("Запрос истёк","#FFAE72");}
       return;
    }
    if(id<=0||id==answeredId)return;
    if(live){rotationValue.Write(8,-id);return;}
    if(pendingId==id){UpdateCountdown();return;}
    Thread.MemoryBarrier();
    string name=ClientField(16),model=ClientField(256);
    string device=name.Length>0?name:(model.Length>0?model:"Неизвестное устройство");
    if(rotationValue.ReadInt32(4)==id)DisplayRequest(id,device);
 }
 void Respond(bool accept){
    int id=pendingId;
    if(id<=0 || !active || live || closing || android || (accept&&!B("confirm").IsEnabled))return;
    if(rotationValue.ReadInt32(4)!=id){PollApproval();return;}
    answeredId=id;
    rotationValue.Write(8,accept?id:-id);
    Normal();
    State(accept?"Подключение…":"Запрос отклонён",accept?"#5ADDA0":"#FFAE72");
 }
 void Message(string msg){
    pendingId=0;
    Get<StackPanel>("joinPanel").Visibility=Visibility.Collapsed;
    T("receiverLabel").Visibility=Visibility.Collapsed;
    pinTimer.Stop();T("pin").Text="";T("pin").Visibility=Visibility.Collapsed;
    T("hint").Text=msg;T("hint").Visibility=Visibility.Visible;
 }
 void Normal(){
    State("Ожидание iPhone","#5ADDA0");
    T("heading").Text="Повтор экрана";
    T("sub").Text="Подключите iPhone и ПК к одной локальной сети.";
    Get<StackPanel>("steps").Visibility=Visibility.Visible;
    ReceiverLabel();
 }
 void Pin(string code){
    if(live||pendingId!=0)return;
    Message("");
    State("Подтвердите подключение","#FFAE72");
    T("heading").Text="Введите код на iPhone";
    T("sub").Text="Введите эти цифры в окне AirPlay на телефоне.";
    Get<StackPanel>("steps").Visibility=Visibility.Collapsed;
    T("hint").Visibility=Visibility.Collapsed;
    T("pin").Text=String.Join("  ",code.ToCharArray().Select(c=>c.ToString()).ToArray());
    T("pin").Visibility=Visibility.Visible;
    pinTimer.Stop();pinTimer.Start();
    if(w.WindowState==WindowState.Minimized)w.WindowState=WindowState.Normal;
    w.Activate();
 }
 void ReadStatus(string line,int instance){
    if(closing || instance!=generation || !active)return;
    if(line.StartsWith("CAST_ROTATION "))TraceTest(line);
    var parts=line.Split(' ');
    if(parts.Length==4&&parts[0]=="CAST_DNS"){
       if(parts[2]!="0"){
          Fail("Windows не удалось объявить AirPlay в этой сети. Выберите другой адаптер. Код "+parts[2]);return;
       }
       if(parts[1]=="_airplay._tcp"){
          if(!live && pendingId==0)Normal();
          TraceTest("name "+receiverName);
          TraceTest("ready "+network.Ip+" "+parts[3]);
          if(testing){
             Snapshot("ready.png");
             TestAngles();
             // Only in the hidden integration test. Exercise the UI with synthetic events.
             DisplayRequest(-1,"iPhone Тест");
             B("confirm").IsEnabled=true;
             Snapshot("approve.png");
             if(T("receiverLabel").Text==receiverName)TraceTest("Approval UI OK");
             Normal();
             ReadStatus("CAST_VIDEO 1",instance);
             if(live)TraceTest("Video UI OK");
             ReadStatus("CAST_VIDEO 0",instance);
          }
       }
    }else if(line.StartsWith("CAST_PIN ")&&Regex.IsMatch(line.Substring(9),@"^\d{4,8}$")){
       Pin(line.Substring(9));
    }else if(line=="CAST_VIDEO 1"){
       live=true;State("Экран подключён","#5ADDA0");
       T("heading").Text="Идёт трансляция";
       T("sub").Text="Изображение с iPhone открыто в отдельном окне. Alt + Enter переключает полный экран.";
       Get<StackPanel>("steps").Visibility=Visibility.Collapsed;
       T("codeIcon").Text="\uE7F4";
       Message("Чтобы закончить, откройте «Повтор экрана» на iPhone и нажмите «Остановить повтор».");
    }else if(line=="CAST_VIDEO 0" &&live){live=false;Normal();}
    else if(line.StartsWith("CAST_TIMEOUT")||line.StartsWith("CAST_INSTANCE"))Fail("Служба обнаружения Windows не отвечает. Проверьте подключение и повторите запуск.");
 }
 async void TestAngles(){
    for(int i=1;i<=4&&!closing;i++){await Task.Delay(700);if(!closing)Rotate(i%4);}
 }
 void Post(Action act){if(!closing)w.Dispatcher.BeginInvoke(act);}
 void Start(){
    Stop();
    if(dir==null)return;
    if(network==null){Fail("Нет локального адреса. Подключитесь к Wi-Fi или Ethernet и выберите сеть внизу.");return;}
    active=true;
    int id=generation;
    B("power").Content="Остановить";
    State("Запускаем AirPlay","#FFB571");
    Message("Объявляем приёмник в локальной сети…");
    receiverName=NewReceiverName(testing);
    string arguments="-n \""+receiverName+"\" -nh -m -key receiver.pem -avdec -vs d3d11videosink ";
    string profile=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LumaCast","Pairing");
    if(testing)profile=Path.Combine(testDir,"TestPairing");
    try{Directory.CreateDirectory(profile);}catch(Exception ex){Fail(ex.Message);return;}
    arguments+=(Toggle("sound").IsChecked==true?"-as wasapi2sink ":"-as 0 ");
    if(Toggle("full").IsChecked==true)arguments+="-fs ";
    var info=new ProcessStartInfo(Path.Combine(dir,"uxplay.exe"),arguments){
        UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=profile,
        RedirectStandardOutput=true,RedirectStandardError=true
    };
    string plugins=Path.Combine(dir,"lib","gstreamer-1.0");
    var env=info.EnvironmentVariables;
    env["GST_PLUGIN_PATH_1_0"]=plugins;
    env["GST_PLUGIN_SYSTEM_PATH_1_0"]=plugins;
    env["GST_REGISTRY_1_0"]=Path.Combine(root,"plugins-"+Path.GetFileName(dir)+".bin");
    env["GST_REGISTRY_FORK"]="no";
    env["LUMACAST_INTERFACE"]=network.Index.ToString();
    env["LUMACAST_ROTATION"]=rotationName;
    try{File.WriteAllText(Path.Combine(profile,"launcher.rc"),"");}catch(Exception ex){Fail(ex.Message);return;}
    env["UXPLAYRC"]="launcher.rc";
    var p=new Process{StartInfo=info,EnableRaisingEvents=true};
    p.ErrorDataReceived+=(s,e)=>{
       var line=e.Data;
       if(!String.IsNullOrEmpty(line)&&line.StartsWith("CAST_"))Post(()=>ReadStatus(line,id));
       else if(testing && line!=null && line.IndexOf("error",StringComparison.OrdinalIgnoreCase)>=0)Post(()=>TraceTest(line));
    };
    p.OutputDataReceived+=(s,e)=>{};
    p.Exited+=(s,e)=>Post(()=>{
       if(id==generation&&active)Fail("Приёмник остановился. Проверьте сеть и драйвер видеокарты, затем нажмите «Запустить».");
    });
    try{
        engine=p;
        p.Start();
        approvalTimer.Start();
        if(job!=IntPtr.Zero)AssignProcessToJobObject(job,p.Handle);
        p.BeginOutputReadLine();p.BeginErrorReadLine();
        TraceTest("pid "+p.Id);
    }catch(Exception ex){Fail(ex.Message);}
 }
 void Stop(){
    approvalTimer.Stop();
    generation++;
    active=false;live=false;
    HaltAndroid();
    pinTimer.Stop();
    if(engine!=null){
       try{if(!engine.HasExited){engine.Kill();engine.WaitForExit(1600);}}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
       engine.Dispose();engine=null;
    }
    rotationValue.Write(4,0);
    rotationValue.Write(8,0);
    answeredId=0;
    if(!closing){
       Normal();
       State("Приём выключен","#90929A");
       B("power").Content="Запустить";
       Message("Нажмите «Запустить», чтобы подключить iPhone.");
    }
 }
 void Fail(string msg){
    Stop();
    State("Не удалось запустить","#FF8566");
    Message(msg);
    TraceTest(msg);
 }
 void SetNetwork(Net n){
    network=n;
    T("network").Text=n==null?"Выбрать сеть":n.ToString();
 }
 void Menu(){
    var m=new ContextMenu{PlacementTarget=B("net"),Placement=PlacementMode.Top};
    Net[] nets=Networks();
    foreach(var net in nets){
       var item=new MenuItem{Header=net.ToString(),IsChecked=network!=null&&net.Ip==network.Ip};
       item.Click+=(s,e)=>{SetNetwork(net);Start();};
       m.Items.Add(item);
    }
    if(nets.Length==0)m.Items.Add(new MenuItem{Header="Подключитесь к локальной сети",IsEnabled=false});
    m.Items.Add(new Separator());
    var refresh=new MenuItem{Header="Определить автоматически"};
    refresh.Click+=(s,e)=>{SetNetwork(Networks().FirstOrDefault());Start();};
    m.Items.Add(refresh);m.IsOpen=true;
 }
 void Help(){
    if(android){AndroidHelp();return;}
    MessageBox.Show(w,"1. Подключите iPhone и ПК к одному роутеру.\n2. В Пункте управления коснитесь «Повтор экрана» и выберите LumaCast с тем же номером, что на ПК.\n3. Если это ваш запрос, нажмите «Подтвердить» в течение 15 секунд. Вводить цифры не нужно. Номер виден всей сети.\n4. Для полного экрана нажмите Alt + Enter в окне видео.\n\nЕсли ПК не виден, проверьте адаптер внизу, изоляцию Wi-Fi и VPN. В доверенной домашней сети разрешите частный доступ в брандмауэре для файла\n"+Path.Combine(dir??root,"uxplay.exe")+"\n\nСмена адаптера, звука или режима экрана перезапускает приёмник. Видео с защитой от копирования может не отображаться.\n\nLumaCast • UxPlay 1.73.7 (GPLv3) • GStreamer","Подключение по AirPlay",MessageBoxButton.OK,MessageBoxImage.Information);
 }
 void Snapshot(string file){
    w.UpdateLayout();
    var bmp=new RenderTargetBitmap(886,560,96,96,PixelFormats.Pbgra32);
    bmp.Render(w.Content as Visual);
    var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
    using(var stream=File.Create(Path.Combine(testDir,file)))png.Save(stream);
 }
 async void Init(){
    try{
      SetNetwork(Networks().FirstOrDefault());
      dir=await Task.Run(()=>Extract());
      if(closing)return;
      B("power").IsEnabled=B("net").IsEnabled=Get<Border>("platform").IsEnabled=true;
      if(testAndroid){await CheckAndroid();return;}
      Start();
      if(testing){
         await Task.Delay(16500);
         if(!closing)w.Close();
      }
    }catch(Exception ex){
       Fail(ex.Message);B("power").IsEnabled=true;
       if(testing)w.Close();
    }
 }
 void Run(string[] args){
    testAndroid=args.Contains("--check-android");
    testing=args.Contains("--check")||testAndroid;
    AppDomain.CurrentDomain.AssemblyResolve+=(s,e)=>{
        if(new AssemblyName(e.Name).Name!="QRCoder")return null;
        using(var st=Asset("QRCoder.dll"))using(var buffer=new MemoryStream()){
           st.CopyTo(buffer);return Assembly.Load(buffer.ToArray());
        }
    };
    testDir=Environment.CurrentDirectory;
    var app=new Application();
    using(var s=Asset("Window.xaml"))w=(Window)XamlReader.Load(s);
    if(testing){
       w.ShowInTaskbar=false;w.ShowActivated=false;w.Opacity=0;
       File.WriteAllText(Path.Combine(testDir,"check.txt"),"");
    }
    using(var s=Asset("app.ico")){
       var icons=new IconBitmapDecoder(s,BitmapCreateOptions.PreservePixelFormat,BitmapCacheOption.OnLoad);
       var icon=icons.Frames.First(frame=>frame.PixelWidth==96);
       icon.Freeze();
       w.Icon=icon;
       Get<Image>("brandIcon").Source=icon;
    }
    using(var s=Asset("art.jpg")){
       var art=new BitmapImage();art.BeginInit();art.StreamSource=s;art.CacheOption=BitmapCacheOption.OnLoad;art.EndInit();art.Freeze();
       foreach(var name in new[]{"largeArt","smallArt"})Get<Border>(name).Background=new ImageBrush(art){Stretch=Stretch.UniformToFill};
    }
    job=Job();
    ConfigurePlatforms();
    approvalTimer.Tick+=(s,e)=>PollApproval();
    B("confirm").Click+=(s,e)=>Respond(true);
    B("decline").Click+=(s,e)=>Respond(false);
    B("power").IsEnabled=B("net").IsEnabled=false;
    B("power").Click+=(s,e)=>{if(android)AndroidPower();else if(active)Stop();else if(dir==null)Init();else{if(network==null)SetNetwork(Networks().FirstOrDefault());Start();}};
    B("help").Click+=(s,e)=>Help();
    B("quit").Click+=(s,e)=>w.Close();
    B("mini").Click+=(s,e)=>w.WindowState=WindowState.Minimized;
    B("net").Click+=(s,e)=>Menu();
    Toggle("sound").Click+=(s,e)=>{T("speaker").Text=Toggle("sound").IsChecked==true?"\uE995":"\uE74F";SettingsChanged();};
    Toggle("full").Click+=(s,e)=>SettingsChanged();
    Get<Border>("drag").MouseLeftButtonDown+=(s,e)=>{if(e.ButtonState==System.Windows.Input.MouseButtonState.Pressed)w.DragMove();};
    pinTimer.Tick+=(s,e)=>{pinTimer.Stop();if(!live&&active)Normal();};
    w.Closing+=(s,e)=>{closing=true;Stop();rotationValue.Dispose();rotationFile.Dispose();if(job!=IntPtr.Zero)CloseHandle(job);};
    w.Loaded+=(s,e)=>Init();
    app.Run(w);
 }
 [STAThread] public static void Main(string[] args){
    using(var mutex=new Mutex(false,args.Contains("--check-android")||args.Contains("--check")?@"Local\LumaCastSelfTest":@"Local\LumaCastAirPlayOne")){
      bool ok;
      try{ok=mutex.WaitOne(0);}catch(AbandonedMutexException){ok=true;}
      if(!ok){if(!args.Contains("--check"))MessageBox.Show("LumaCast уже запущен.");return;}
      try{new LumaCast().Run(args);}
      catch(Exception ex){
         if(args.Contains("--check"))File.WriteAllText("fatal.log",ex.ToString());
         else MessageBox.Show(ex.Message,"LumaCast");
      }finally{mutex.ReleaseMutex();}
    }
 }
}
