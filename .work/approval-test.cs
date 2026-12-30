using System;
using System.IO;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Threading;
class ApprovalTest {
    [STAThread] public static void Main(){
        new LumaCast().CheckRequests();
    }
}
partial class LumaCast {
    Process Sender(bool mapped){
        var info=new ProcessStartInfo("approval-test.exe"){UseShellExecute=false,CreateNoWindow=true};
        info.EnvironmentVariables["LUMACAST_ROTATION"]=mapped?rotationName:"";
        return Process.Start(info);
    }
    void Require(bool ok,string message){
        if(!ok)throw new Exception(message);
        Console.WriteLine("OK "+message);
    }
    void AwaitPrompt(){
        for(int i=0;i<200 && rotationValue.ReadInt32(4)<=0;i++)Thread.Sleep(10);
        PollApproval();
        Require(pendingId>0&&T("sender").Text=="iPhone Тест"&&T("receiverLabel").Text==receiverName,"phone + receiver names");
        Thread.Sleep(410);
        PollApproval();
    }
    void Outcome(Process p,int expected,int limit,string step){
        using(p){Require(p.WaitForExit(limit)&&p.ExitCode==expected,step);}
        PollApproval();
    }
    public void CheckRequests(){
        using(var s=Asset("Window.xaml"))w=(Window)XamlReader.Load(s);
        ConfigurePlatforms();
        try{
            Require(simpleCast&&server==null,"Miracast starts without ADB");
            string listing="other _adb-tls-connect._tcp 192.168.1.2:30000\nadb-test _adb-tls-connect._tcp. 192.168.1.4:31000";
            Require(Service(listing,"connect","adb-test",null)=="192.168.1.4:31000","last Android by service id");
            Require(Service(listing,"connect","unpaired",null)==null,"no fallback to different Android");
            Require(Service(listing,"pairing","adb-test",null)==null,"pairing and connection services separate");
            receiverName=NewReceiverName(false);
            active=true;
            Normal();
            B("confirm").Click+=(s,e)=>Respond(true);
            B("decline").Click+=(s,e)=>Respond(false);
            Outcome(Sender(false),1,2000,"no channel denied");
            var p=Sender(true);
            AwaitPrompt();
            int first=pendingId;
            Outcome(Sender(true),1,2000,"concurrent request denied");
            B("confirm").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Outcome(p,0,2000,"confirmation accepted");
            p=Sender(true);
            AwaitPrompt();
            rotationValue.Write(8,first);
            Require(!p.WaitForExit(200),"late approval ignored");
            B("decline").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Outcome(p,1,2000,"decline");
            p=Sender(true);
            AwaitPrompt();
            Outcome(p,1,16000,"timeout");
            Require(pendingId==0 && Get<StackPanel>("joinPanel").Visibility==Visibility.Collapsed,"prompt cleared");
        }finally{
            rotationValue.Dispose();rotationFile.Dispose();
        }
    }
}
