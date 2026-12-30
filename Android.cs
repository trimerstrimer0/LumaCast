using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class LumaCast {
 bool simpleCast=true;
 string rememberedEndpoint,rememberedId;
 static readonly string lastPhone=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LumaCast","LastAndroid.txt");
 static string DisplayApp(){
    const string family="Microsoft.PPIProjection_cw5n1h2txyewy";
    string manifest=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"SystemApps",family,"AppxManifest.xml");
    if(!File.Exists(manifest))return null;
    try{
       using(var r=System.Xml.XmlReader.Create(manifest)){
          while(r.Read()){
             if(r.NodeType!=System.Xml.XmlNodeType.Element||r.LocalName!="Application")continue;
             string id=r.GetAttribute("Id");
             if(id!=null&&Regex.IsMatch(id,@"^[A-Za-z0-9.]+$"))return family+"!"+id;
          }
       }
    }catch{}
    return null;
 }
 void MethodControls(){
    bool system=android&&simpleCast;
    Visible("castSettings",system);
    Visible("devices",android&&!system);
    foreach(var item in new[]{"rotate","sound","full"})Visible(item,!system);
 }
 bool installingDisplay;
 async void InstallDisplay(){
    if(installingDisplay||testing)return;
    if(MessageBox.Show(w,"Установить компонент Windows «Беспроводной дисплей»?\n\nПонадобятся права администратора и, возможно, интернет для загрузки компонента. Передача экрана остаётся локальной. Автоматической перезагрузки не будет.","LumaCast · Miracast",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
    installingDisplay=true;
    CastPage();
    string result=null;
    try{
       string system=Environment.GetFolderPath(Environment.SpecialFolder.System);
       var start=new ProcessStartInfo(Path.Combine(system,"Dism.exe"),"/Online /Add-Capability /CapabilityName:App.WirelessDisplay.Connect~~~~0.0.1.0 /NoRestart"){
          WorkingDirectory=system,UseShellExecute=true,Verb="runas",WindowStyle=ProcessWindowStyle.Hidden
       };
       using(var process=Process.Start(start)){
          await Task.Run(()=>process.WaitForExit());
          if(process.ExitCode==3010)result="Windows просит перезагрузить ПК для завершения установки.";
          else if(process.ExitCode!=0||DisplayApp()==null)result="Откройте настройки проецирования и добавьте «Беспроводной дисплей» вручную или выберите USB.";
       }
    }catch(System.ComponentModel.Win32Exception ex){
       result=ex.NativeErrorCode==1223?"Установка отменена. Для показа через кабель выберите USB.":"Не удалось установить компонент. Откройте настройки проецирования.";
    }catch{result="Не удалось установить компонент. Проверьте настройки проецирования.";}
    installingDisplay=false;
    if(closing||!android||!simpleCast)return;
    CastPage();
    if(result!=null)T("androidHint").Text=result;
    else OpenProjection(false);
 }
 void CastPage(){
    bool present=DisplayApp()!=null;
    State(present?"Готово к запуску":"Настройка Windows","#FFB571");
    T("androidHeading").Text="Без кабеля и отладки";
    T("a1").Text=present?"Включите Wi-Fi на ПК и телефоне. Нажмите «Открыть приёмник».":"Включите Wi-Fi. Один раз установите «Беспроводной дисплей» кнопкой внизу.";
    T("a2").Text="На Android откройте шторку и выберите Smart View или «Трансляция».";
    T("a3").Text="Выберите этот ПК в списке на телефоне. Подтвердите запрос Windows.";
    T("androidHint").Text="Нужен Miracast на обоих устройствах. Для управления с ПК выберите QR или USB.";
    Card("\uE7F4",Environment.MachineName,"Имя компьютера для поиска на телефоне");
    B("power").IsEnabled=!installingDisplay;
    B("power").Content=installingDisplay?"Установка…":present?"Открыть приёмник":"Установить дисплей";
    if(installingDisplay){
       State("Установка компонента","#FFB571");
       T("androidHint").Text="Windows устанавливает компонент. После завершения откроется окно приёмника.";
    }
 }
 void OpenProjection(bool settings){
    try{
       string app=DisplayApp();
       if(!settings && app==null){InstallDisplay();return;}
       if(settings){
           Process.Start(new ProcessStartInfo("ms-settings:project"){UseShellExecute=true});
       }else{
           Process.Start(new ProcessStartInfo("explorer.exe",@"shell:AppsFolder\"+app){UseShellExecute=true});
           State("Приёмник Windows","#5ADDA0");
           T("androidHint").Text="Видео и звук открываются в окне Windows. Для завершения закройте его или остановите трансляцию на телефоне.";
       }
    }catch{T("androidHint").Text="Откройте «Параметры» → «Система» → «Проецирование на этот компьютер» или выберите USB.";}
 }
 void RememberPhone(string id,string title){
    if(testing||String.IsNullOrEmpty(id)||!Regex.IsMatch(id,@"^[\w.-]{1,160}$"))return;
    try{
       Directory.CreateDirectory(Path.GetDirectoryName(lastPhone));
       File.WriteAllLines(lastPhone,new[]{id,title});
    }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 string[] LastPhone(){
    try{
       if(!testing&&File.Exists(lastPhone)){
          var pair=File.ReadAllLines(lastPhone);
          if(pair.Length==2&&Regex.IsMatch(pair[0],@"^[\w.-]{1,160}$"))return pair;
       }
    }catch(IOException){}catch(UnauthorizedAccessException){}
    return null;
 }
 async void Reconnect(){
    if(!android||usb||simpleCast||rememberedEndpoint==null||rememberedId==null)return;
    string dest=rememberedEndpoint,id=rememberedId;
    int token=++androidId;
    Visible("reconnect",false);
    Get<Image>("qr").Source=null;
    Card("\uE701","Подключение…","Проверяем доступ к телефону");
    State("Подключение…","#FFB571");
    try{
       await Adb(token,"connect "+dest);
       for(int i=0;i<8&&Valid(token);i++){
          var devices=ParseDevices(await Adb(token,"devices -l"));
          if(!Valid(token))return;
          var d=devices.Find(x=>x.Status=="device"&&(x.Serial==dest||x.Serial==id||x.Serial==id+"._adb-tls-connect._tcp"));
          if(d!=null){Play(d);return;}
          await Task.Delay(500);
       }
    }catch{}
    if(Valid(token))AndroidError("Не удалось восстановить связь. Создайте новый QR-код и повторите сопряжение.");
 }
 bool android,usb,testAndroid;
 int androidId,rotation;
 string serial,adbSocket;
 Process server,viewer;
 readonly string rotationName=@"Local\LumaCastOrientation"+Guid.NewGuid().ToString("N");
 MemoryMappedFile rotationFile;
 MemoryMappedViewAccessor rotationValue;
 static readonly string[] angles={"Авто","90°","180°","270°"};
 static readonly string warn="Отладка даёт ПК расширенный доступ. Используйте свой ПК и выключите отладку после сеанса.";
 string bin {get{return Path.Combine(dir,"Android");}}
 void Visible(string id,bool show){Get<FrameworkElement>(id).Visibility=show?Visibility.Visible:Visibility.Collapsed;}
 void ConfigurePlatforms(){
   rotationFile=MemoryMappedFile.CreateNew(rotationName,512);
   rotationValue=rotationFile.CreateViewAccessor();
   Get<RadioButton>("iosTab").Checked+=(s,e)=>SelectPhone(false);
   Get<RadioButton>("androidTab").Checked+=(s,e)=>SelectPhone(true);
   Get<RadioButton>("castTab").Checked+=(s,e)=>ChangeMethod(false);
   B("castSettings").Click+=(s,e)=>OpenProjection(true);
   B("reconnect").Click+=(s,e)=>Reconnect();
   w.Activated+=(s,e)=>{if(android&&simpleCast&&!installingDisplay&&DisplayApp()!=null&&(string)B("power").Content=="Установить дисплей")CastPage();};
   Get<RadioButton>("wifiTab").Checked+=(s,e)=>ChangeMethod(false);
   Get<RadioButton>("usbTab").Checked+=(s,e)=>ChangeMethod(true);
   Toggle("controlPhone").Click+=(s,e)=>RestartViewer();
   B("rotate").Click+=(s,e)=>{
     var m=new ContextMenu{PlacementTarget=B("rotate"),Placement=PlacementMode.Top};
     for(int i=0;i<4;i++){
       int index=i;
       var option=new MenuItem{Header=i==0?"Авто · как на телефоне":angles[i],IsChecked=i==rotation};
       option.Click+=(a,b)=>Rotate(index);m.Items.Add(option);
     }
     m.IsOpen=true;
   };
   B("devices").Click+=(s,e)=>ChooseDevice(false);
 }
 void Rotate(int angle){
    rotation=angle;rotationValue.Write(0,angle);T("rotation").Text=angles[rotation];
    if(android && viewer!=null)RestartViewer();
 }
 void SettingsChanged(){
   if(android){if(viewer!=null)RestartViewer();}
   else if(active)Start();
 }
 void SelectPhone(bool value){
   if(dir==null||closing||android==value)return;
   Stop();android=value;B("power").IsEnabled=true;
   Visible("iosView",!android);Visible("net",!android);
   Visible("androidView",android);Visible("devices",android);
   T("iosDot").Foreground=android?Brushes.Gray:(Brush)w.FindResource("accent");
   T("androidDot").Foreground=android?(Brush)w.FindResource("accent"):Brushes.Gray;
   MethodControls();
   if(android)AndroidIdle();else Start();
 }
 void ChangeMethod(bool cable){
    usb=cable;
    simpleCast=Get<RadioButton>("castTab").IsChecked==true;
    MethodControls();
    if(android){HaltAndroid();AndroidIdle();}
 }
 static void EndProcess(Process p){
   if(p==null)return;
   try{if(!p.HasExited){p.Kill();p.WaitForExit(900);}}catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
   p.Dispose();
 }
 void HaltAndroid(){
   androidId++;
   ResetControl();
   Visible("reconnect",false);
   rememberedEndpoint=rememberedId=null;
   EndProcess(viewer);viewer=null;
   EndProcess(server);server=null;
   adbSocket=null;serial=null;
   Get<Image>("qr").Source=null;
 }
 void Card(string icon,string title,string hint){
    Visible("qrBlock",false);Visible("androidCard",true);
    T("phoneSymbol").Text=icon;T("cardTitle").Text=title;T("cardHint").Text=hint;
 }
 void AndroidIdle(){
    Visible("androidSteps",true);T("androidHeading").Text="Подключение Android";
    T("androidHint").Text=warn;
    B("power").IsEnabled=true;
    if(simpleCast){CastPage();return;}
    if(usb){
      State("Подключение по USB","#FFAF72");
      T("a1").Text="В настройках телефона откройте «Для разработчиков».";
      T("a2").Text="Включите «Отладку по USB» и подключите кабель с передачей данных.";
      T("a3").Text="Разрешите отладку на телефоне. Окно трансляции откроется автоматически.";
      Card("\uE88E","Android · USB","Подключите телефон к этому ПК");
      B("power").Content="Подключить USB";
      if(!testing)ChooseDevice(true);
    }else{
      T("a1").Text="Подключите оба устройства к одной сети Wi-Fi.";
      T("a2").Text="В настройках Android откройте «Для разработчиков» → «Беспроводная отладка».";
      T("a3").Text="Нажмите «Связать с помощью QR-кода» и отсканируйте код слева.";
      Wireless();
    }
 }
 void AndroidPower(){
   if(simpleCast){OpenProjection(false);return;}
   if(viewer!=null){HaltAndroid();Card("\uE71A","Трансляция завершена","Можно подключиться снова");State("Остановлено","#AFB0BA");
      T("androidHint").Text=warn;T("androidHeading").Text="Повтор экрана";B("power").Content=usb?"Подключить USB":"Новый QR-код";return;}
   if(usb){Visible("androidSteps",true);ChooseDevice(true);}
   else{HaltAndroid();AndroidIdle();}
 }
 void AndroidHelp(){
   if(simpleCast){
      MessageBox.Show(w,"Для подключения без отладки нужен Miracast. Включите Wi-Fi на ПК и телефоне. В дополнительных компонентах Windows выберите «Просмотреть компоненты», найдите «Беспроводной дисплей» и установите его один раз. Для установки может понадобиться интернет. Вернитесь в LumaCast и откройте приёмник.\n\nНа телефоне нажмите Smart View или «Трансляция» и выберите имя компьютера. Если телефон поддерживает только Google Cast, используйте QR или USB. Разрешайте только свои запросы. Показом управляет Windows.","Android · Miracast",MessageBoxButton.OK,MessageBoxImage.Information);
      return;
   }
   MessageBox.Show(w,"Android 11 и новее поддерживает сопряжение по Wi-Fi. Для USB нужен Android 5 или новее. Устанавливать приложение на телефон не требуется.\n\nЕсли раздел «Для разработчиков» скрыт, откройте «О телефоне» и нажмите на «Номер сборки» 7 раз. На Samsung он находится в «Сведениях о ПО». Для Wi-Fi используйте сканер в разделе беспроводной отладки, а не обычную камеру.\n\nУже связанный телефон выберите через «Устройства». Если не видите его, используйте новый QR-код или USB. Проверьте, что Wi-Fi не изолирует клиентов.\n\nПосле подключения нажмите «Управлять с ПК». Правый клик — назад, средний — домой. Нажмите «Отключить управление», чтобы оставить только просмотр. На некоторых Xiaomi для ввода дополнительно нужна «Отладка по USB (настройки безопасности)» и перезагрузка.\n\n Сама отладка даёт компьютеру расширенные возможности. Отключите её после работы. Для удаления доверия выберите ПК в «Беспроводной отладке» и нажмите «Забыть».\n\nАвто следует ориентации экрана телефона. В окне видео Alt + ← или → поворачивает изображение, Alt + F включает полный экран.","Android · LumaCast",MessageBoxButton.OK,MessageBoxImage.Information);
 }
 static string Nonce(int bytes){
   byte[] b=new byte[bytes];using(var rng=RandomNumberGenerator.Create())rng.GetBytes(b);
   return BitConverter.ToString(b).Replace("-","");
 }
 static BitmapSource QR(string value){
   using(var gen=new QRCoder.QRCodeGenerator())
   using(var qr=gen.CreateQrCode(value,QRCoder.QRCodeGenerator.ECCLevel.M)){
     int size=qr.ModuleMatrix.Count;byte[] pixels=new byte[size*size];
     for(int y=0;y<size;y++)for(int x=0;x<size;x++)pixels[y*size+x]=qr.ModuleMatrix[y][x]?(byte)0:(byte)255;
     var bitmap=BitmapSource.Create(size,size,96,96,PixelFormats.Gray8,null,pixels,size);bitmap.Freeze();return bitmap;
   }
 }
 ProcessStartInfo Command(string name,string args){
   var info=new ProcessStartInfo(Path.Combine(bin,name),args){UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=bin,
     RedirectStandardOutput=true,RedirectStandardError=true};
   info.EnvironmentVariables["ADB_SERVER_SOCKET"]=adbSocket;
   info.EnvironmentVariables["ADB"]=Path.Combine(bin,"adb.exe");
   info.EnvironmentVariables["SCRCPY_SERVER_PATH"]=Path.Combine(bin,"scrcpy-server");
   info.EnvironmentVariables.Remove("ANDROID_SERIAL");
   info.EnvironmentVariables.Remove("ANDROID_ADB_SERVER_PORT");
   if(testAndroid){info.EnvironmentVariables["SDL_VIDEODRIVER"]="dummy";info.EnvironmentVariables["SDL_AUDIODRIVER"]="dummy";}
   return info;
 }
 void EnsureServer(){
   if(server!=null&&!server.HasExited)return;
   EndProcess(server);server=null;
   var listener=new TcpListener(IPAddress.Loopback,0);listener.Start();
   int port=((IPEndPoint)listener.LocalEndpoint).Port;listener.Stop();
   adbSocket="tcp:"+port;
   var p=new Process{StartInfo=Command("adb.exe","-L "+adbSocket+" server nodaemon")};
   p.StartInfo.EnvironmentVariables.Remove("ADB_SERVER_SOCKET");
   p.StartInfo.EnvironmentVariables["ADB_MDNS_AUTO_CONNECT"]="0";
   p.OutputDataReceived+=(s,e)=>{};p.ErrorDataReceived+=(s,e)=>{};
   p.Start();server=p;
   if(job!=IntPtr.Zero)AssignProcessToJobObject(job,p.Handle);
   p.BeginOutputReadLine();p.BeginErrorReadLine();
 }
 bool Valid(int token){return android&&!closing&&token==androidId;}
 async Task<string> Adb(int token,string args,string answer=null){
   if(!Valid(token))return "";
   if(server==null||server.HasExited){
      EnsureServer();await Task.Delay(750);
   }
   if(!Valid(token))return "";
   if(server==null||server.HasExited)throw new IOException();
   var info=Command("adb.exe",args);info.RedirectStandardInput=true;
   return await Task.Run(()=>{
     using(var p=new Process{StartInfo=info}){
       p.Start();var result=p.StandardOutput.ReadToEndAsync();var errors=p.StandardError.ReadToEndAsync();
       if(answer!=null)p.StandardInput.WriteLine(answer);
       p.StandardInput.Close();
       for(int i=0;i<120&&!p.WaitForExit(100);i++){
          if(token!=System.Threading.Volatile.Read(ref androidId))break;
       }
       if(!p.HasExited){try{p.Kill();}catch{}return "";}
       return result.Result+"\n"+errors.Result;
     }
   });
 }
 static bool LocalIP(string ip){
    IPAddress address;if(!IPAddress.TryParse(ip,out address)||address.AddressFamily!=AddressFamily.InterNetwork)return false;
    var b=address.GetAddressBytes();
    return b[0]==10 || b[0]==192&&b[1]==168 || b[0]==172&&b[1]>=16&&b[1]<=31;
 }
 static string Service(string listing,string type,string expected,string address){
    foreach(var line in listing.Split('\n')){
      var m=Regex.Match(line,@"^\s*([^\s]+)\s+(_adb-tls-(?:pairing|connect)\._tcp)\.?\s+(\d+\.\d+\.\d+\.\d+):(\d{1,5})\s*$");
      if(!m.Success||m.Groups[2].Value!="_adb-tls-"+type+"._tcp")continue;
      string id=m.Groups[1].Value,ip=m.Groups[3].Value;
      if(expected!=null&&id!=expected)continue;
      if(!LocalIP(ip)||address!=null&&ip!=address)continue;
      int port=int.Parse(m.Groups[4].Value);if(port>0&&port<65536)return ip+":"+port;
    }
    return null;
 }
 class Device{public string Serial,Title,Status;}
 static List<Device> ParseDevices(string listing){
    var found=new List<Device>();
    foreach(var line in listing.Split('\n')){
      var m=Regex.Match(line,@"^([a-zA-Z0-9_:.][a-zA-Z0-9_:.-]{0,180})\s+(device|unauthorized|offline)\b(.*)$");
      if(!m.Success)continue;
      var model=Regex.Match(m.Groups[3].Value,@"(?:^|\s)model:([\w.-]+)");
      var serial=m.Groups[1].Value;
      found.Add(new Device{Serial=serial,Title=model.Success?model.Groups[1].Value.Replace('_',' '):serial,Status=m.Groups[2].Value});
    }
    return found;
 }
 void AndroidError(string msg){
   HaltAndroid();
   State("Нет подключения","#FF985F");
   Card("\uE946","Подключение Android",msg);
   T("androidHint").Text="Проверьте разрешение на телефоне. Подробнее — в справке «?» вверху окна.";
   B("power").Content=usb?"Подключить USB":"Новый QR-код";B("power").IsEnabled=true;
 }
 async void Wireless(){
   int token=++androidId;
   try{
     var last=LastPhone();
     var service="studio-"+Nonce(5);var password=Nonce(12);
     Get<Image>("qr").Source=QR("WIFI:T:ADB;S:"+service+";P:"+password+";;");
     Visible("androidCard",false);Visible("qrBlock",true);
     State("Ожидание Android","#5ADDA0");B("power").Content="Обновить QR";
     T("qrLabel").Text="Android 11 и новее  ·  3 минуты";
     var until=DateTime.UtcNow.AddMinutes(3);
     while(Valid(token)&&DateTime.UtcNow<until){
        var listing=await Adb(token,"mdns services");
        if(!Valid(token))return;
        var endpoint=Service(listing,"pairing",service,null);
        if(endpoint==null){
           if(last!=null){
              rememberedId=last[0];
              rememberedEndpoint=Service(listing,"connect",rememberedId,null);
              T("reconnectLabel").Text="Подключить "+last[1];
              Visible("reconnect",rememberedEndpoint!=null);
              T("androidHeading").Text=rememberedEndpoint!=null?"Знакомый телефон":"Подключение Android";
              Visible("androidSteps",rememberedEndpoint==null);
           }
           await Task.Delay(1350);continue;
        }
        Visible("reconnect",false);
        Card("\uE701","Подключение…","Проверяем сопряжение");
        Get<Image>("qr").Source=null;
        State("Сопряжение…","#FFB571");
        var paired=await Adb(token,"pair "+endpoint,password);
        if(!Valid(token))return;
        if(!paired.Contains("Successfully paired")){AndroidError("Сопряжение не удалось. Создайте новый код.");return;}
        string host=endpoint.Split(':')[0];
        var guid=Regex.Match(paired,@"guid=([a-zA-Z0-9_.-]+)");
        string id=guid.Success?guid.Groups[1].Value:null;
        State("Подключение…","#FFB571");
        for(int i=0;i<18&&Valid(token);i++){
           string dest=Service(await Adb(token,"mdns services"),"connect",id,host);
           if(dest!=null && i%3==0)await Adb(token,"connect "+dest);
           var all=ParseDevices(await Adb(token,"devices -l"));
           if(!Valid(token))return;
           var target=all.Find(d=>d.Status=="device"&&(d.Serial==dest || (id!=null&&(d.Serial==id||d.Serial==id+"._adb-tls-connect._tcp"))));
           if(target!=null){RememberPhone(id,target.Title);Play(target);return;}
           await Task.Delay(850);
        }
        if(Valid(token))AndroidError("Телефон связан. Если его нет в «Устройствах», проверьте Wi-Fi или подключите USB.");
        return;
     }
     if(Valid(token))AndroidError("Срок действия QR-кода истёк. Создайте новый код.");
   }catch{if(Valid(token))AndroidError("Не удалось запустить беспроводное подключение.");}
 }

 async void ChooseDevice(bool cable){
   if(!android)return;
   int token=androidId;
   B("devices").IsEnabled=false;
   if(cable){B("power").IsEnabled=false;B("power").Content="Ищем телефон…";}
   try{
     if(cable){
       T("androidHint").Text="Разблокируйте телефон и подтвердите разрешение отладки по USB.";
       State("Поиск по USB…","#FFB571");
     }
     var found=new List<Device>();
     for(int i=0;i<(cable?25:1);i++){
       found=ParseDevices(await Adb(token,"devices -l"));
       if(!Valid(token))return;
       if(cable)found.RemoveAll(d=>d.Serial.Contains(":")||d.Serial.StartsWith("emulator-")||d.Serial.Contains("_adb-tls"));
       if(found.Any(d=>d.Status=="device"))break;
       if(cable){
         if(found.Count>0)T("androidHint").Text="На Android подтвердите «Разрешить отладку по USB?» для вашего ПК.";
         await Task.Delay(800);
       }
     }
     if(!Valid(token))return;
     if(cable&&found.Count==1&&found[0].Status=="device"){Play(found[0]);return;}
     if(cable&&found.All(d=>d.Status!="device")){AndroidError("Нет доступа к USB. Проверьте кабель и подтвердите запрос на телефоне.");return;}
     var menu=new ContextMenu{PlacementTarget=B("devices"),Placement=PlacementMode.Top};
     foreach(var d in found){
        var option=new MenuItem{Header=d.Title+"  ·  "+d.Serial+(d.Status=="device"?"":"  ·  Нет доступа"),IsEnabled=d.Status=="device"};
        option.Click+=(s,e)=>{if(Valid(token))Play(d);};
        menu.Items.Add(option);
     }
     if(found.Count==0)menu.Items.Add(new MenuItem{Header="Подключённых устройств нет",IsEnabled=false});
     menu.IsOpen=true;
   }catch{if(Valid(token))AndroidError("Не удалось получить список устройств.");}
   finally{
      B("devices").IsEnabled=true;
      if(cable&&android&&usb&&viewer==null&&Valid(token)){B("power").IsEnabled=true;B("power").Content="Подключить USB";}
   }
 }
 void ResetControl(){
   Toggle("controlPhone").IsChecked=false;
   Visible("controlPhone",false);
 }
 void RestartViewer(){
   string id=serial,title=T("cardTitle").Text;
   if(id==null||viewer==null||viewer.HasExited){ResetControl();return;}
   Play(new Device{Serial=id,Title=title,Status="device"},Toggle("controlPhone").IsChecked==true);
 }
 string ViewerArgs(string device,bool control){
   string mode=control?"Управление":"Просмотр";
   string args="--serial="+device+" --window-title=\"LumaCast · Android · "+mode+"\" --no-power-on --max-size=1920 --display-orientation="+(90*rotation);
   args+=control?" --no-clipboard-autosync":" --no-control";
   if(Toggle("sound").IsChecked!=true)args+=" --no-audio";
   if(Toggle("full").IsChecked==true)args+=" --fullscreen";
   return args;
 }
 void Play(Device selected,bool control=false){
   if(!android||closing||selected.Status!="device"||simpleCast)return;
   B("power").IsEnabled=true;
   Visible("reconnect",false);
   int token=++androidId;
   EndProcess(viewer);viewer=null;
   serial=selected.Serial;
   string args=ViewerArgs(serial,control);
#if INTEGRATION
   if(testAndroid&&Environment.GetCommandLineArgs().Contains("--test-control"))
      args+=" --no-audio --window-x=10000 --window-y=10000 --window-width=360 --window-height=640";
   else if(testAndroid)args+=" --no-window --no-audio --time-limit=6 --record=cast-test.mkv";
#endif
   Get<Image>("qr").Source=null;
   Card("\uE7F4",selected.Title,"Открываем окно трансляции…");
   Visible("androidSteps",false);
   Toggle("controlPhone").IsChecked=control;
   T("controlLabel").Text=control?"Отключить управление":"Управлять с ПК";
   Visible("controlPhone",true);
   T("androidHeading").Text=control?"Мышь и клавиатура":"Только просмотр";
   T("androidHint").Text=control?
     "Левый клик — касание. Зажмите и тяните для свайпа. Правый клик — назад, средний — домой. Для ввода нажмите на поле в окне видео.\n\nAlt + F — полный экран. Alt + ← или → — поворот.":
     "Чтобы пользоваться мышью и клавиатурой, включите управление. Окно видео откроется заново. При следующем подключении управление выключится.\n\nAlt + F — полный экран. Alt + ← или → — поворот.";
   B("power").Content="Остановить";State("Подключение…","#FFB571");
   var info=Command("scrcpy.exe",args);
#if INTEGRATION
   if(testAndroid&&Environment.GetCommandLineArgs().Contains("--test-control"))
      info.EnvironmentVariables.Remove("SDL_VIDEODRIVER");
#endif
   if(testAndroid)info.WorkingDirectory=testDir;
   var p=new Process{StartInfo=info,EnableRaisingEvents=true};
   viewer=p;
   DataReceivedEventHandler changed=(s,e)=>{
     var line=e.Data;if(String.IsNullOrEmpty(line))return;
#if INTEGRATION
     if(testAndroid)Post(()=>TraceTest(line));
#endif
     if(control&&line.Contains("INJECT_EVENTS"))
        Post(()=>{if(Valid(token))T("androidHint").Text="Телефон запретил ввод. На некоторых Xiaomi нужна «Отладка по USB (настройки безопасности)» и перезагрузка телефона. Можно отключить управление и продолжить просмотр.";});
     if(line.Contains("Texture:")||line.Contains("Renderer:")||line.Contains("Recording started")||line.Contains("New texture:"))
        Post(()=>{if(Valid(token)){State("Экран подключён","#5ADDA0");T("cardHint").Text=control?"Управление с ПК включено":"Трансляция в отдельном окне";}});
   };
   p.ErrorDataReceived+=changed;p.OutputDataReceived+=changed;
   p.Exited+=(s,e)=>Post(()=>{
       if(!Valid(token))return;
       var exit=p.ExitCode;
       viewer=null;p.Dispose();serial=null;ResetControl();
       if(exit!=0)AndroidError("Не удалось получить видео. Проверьте связь и разрешение отладки, попробуйте отключить звук.");
       else{
          Card("\uE71A","Трансляция завершена","Выберите телефон в меню «Устройства»");
          T("androidHint").Text=warn;T("androidHeading").Text="Повтор экрана";
          State("Остановлено","#AFB0BA");
          B("power").Content=usb?"Подключить USB":"Новый QR-код";
       }
   });
   try{
      p.Start();if(job!=IntPtr.Zero)AssignProcessToJobObject(job,p.Handle);
      p.BeginErrorReadLine();p.BeginOutputReadLine();
   }catch{AndroidError("Не удалось запустить scrcpy.");}
 }
#if INTEGRATION
 [System.Runtime.InteropServices.DllImport("user32.dll",EntryPoint="PostMessageW")]
 static extern bool SendTestInput(IntPtr window,uint message,IntPtr buttons,IntPtr point);
 async Task TestControl(Device emulator){
   // Only invoked for the isolated test emulator on the loopback interface.
   if(emulator.Serial!="127.0.0.1:5577")throw new InvalidOperationException();
   string shell="-s "+emulator.Serial+" shell ";
   const string settings="am start -W -f 0x10008000 -a android.settings.SETTINGS";
   const string activity="dumpsys activity activities | grep topResumedActivity";
   await Adb(androidId,shell+settings);
   Play(emulator);
   for(int i=0;i<3;i++){
      if(i>0){
        Toggle("controlPhone").IsChecked=i==1;
        Toggle("controlPhone").RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
      }
      for(int k=0;k<50&&viewer!=null;k++){
         viewer.Refresh();
         if(viewer.MainWindowHandle!=IntPtr.Zero)break;
         await Task.Delay(200);
      }
      await Task.Delay(1500);
      if(viewer==null||viewer.MainWindowHandle==IntPtr.Zero){TraceTest("No viewer");break;}
      Snapshot("control-"+i+".png");
      var hwnd=viewer.MainWindowHandle;
      var point=new IntPtr(320*65536+180);
      bool sent=SendTestInput(hwnd,0x204,new IntPtr(2),point);
      await Task.Delay(120);
      sent&=SendTestInput(hwnd,0x205,IntPtr.Zero,point);
      await Task.Delay(1900);
      string focus=await Adb(androidId,shell+activity);
      bool correct=i==1?focus.Contains("LauncherActivity"):focus.Contains("SettingsHomepageActivity");
      TraceTest("Control step "+i+": "+(sent&&correct)+" "+focus.Trim());
      if(i==1){
         await Adb(androidId,shell+settings);
         await Task.Delay(1800);
         // DOWN, ENTER opens Settings search on the Android 17 test image.
         foreach(int key in new[]{0x28,0x0D}){
            int scan=key==0x28?0x150:0x1C;
            SendTestInput(hwnd,0x100,new IntPtr(key),new IntPtr(1|(scan<<16)));
            await Task.Delay(100);
            SendTestInput(hwnd,0x101,new IntPtr(key),new IntPtr(unchecked((int)0xc0000001)|(scan<<16)));
            await Task.Delay(450);
         }
         await Task.Delay(2000);
         focus=await Adb(androidId,shell+activity);
         TraceTest("Keyboard: "+focus.Contains("SearchActivity")+" "+focus.Trim());
         await Adb(androidId,shell+settings);
      }
   }
   HaltAndroid();
   TraceTest("Control reset: "+(Toggle("controlPhone").IsChecked==false&&!Toggle("controlPhone").IsVisible));
 }
#endif
 async Task CheckAndroid(){
    Get<RadioButton>("androidTab").IsChecked=true;
    Snapshot("cast.png");
    TraceTest("Cast tab: "+(simpleCast&&server==null));
    Get<RadioButton>("wifiTab").IsChecked=true;
    await Task.Delay(1500);
    Snapshot("wifi.png");
    TraceTest("QR: "+(Get<Image>("qr").Source!=null));
    var listing=await Adb(androidId,"mdns check");TraceTest("mDNS: "+listing.Contains("mdns daemon"));
    Get<RadioButton>("usbTab").IsChecked=true;
    await Task.Delay(450);
    Snapshot("usb.png");
#if INTEGRATION
    if(Environment.GetCommandLineArgs().Contains("--test-emulator")){
      await Adb(androidId,"connect 127.0.0.1:5577");
      await Task.Delay(1500);
      var all=ParseDevices(await Adb(androidId,"devices -l"));
      var emu=all.Find(d=>d.Serial=="127.0.0.1:5577"&&d.Status=="device");
      TraceTest("emulator: "+(emu!=null));
      if(emu!=null&&Environment.GetCommandLineArgs().Contains("--test-control"))await TestControl(emu);
      else if(emu!=null){Rotate(1);Play(emu);await Task.Delay(11000);}
    }
#endif
    w.Close();
 }
}
