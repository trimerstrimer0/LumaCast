
#define _WIN32_WINNT 0x0A00
#define NTDDI_VERSION 0x0A00000C
#include <winsock2.h>
#include <windows.h>
#include <windns.h>
#include <string>
#include <vector>
#include <cstdio>
#include <cstdlib>
#include <cstring>

// The seven DNS-SD functions used by UxPlay. Only advertise via Windows mDNS.
#define API extern "C" __declspec(dllexport)
using Text = std::vector<unsigned char>;
struct Record {Text *data;};
API void WINAPI TXTRecordCreate(Record *rec, unsigned short,void*) {rec->data=new Text();}
API void WINAPI TXTRecordDeallocate(Record *rec){delete rec->data;rec->data=nullptr;}
API unsigned short WINAPI TXTRecordGetLength(const Record *r){return (unsigned short)r->data->size();}
API const void * WINAPI TXTRecordGetBytesPtr(const Record *r){return r->data->data();}
API int WINAPI TXTRecordSetValue(Record *r,const char *key,unsigned char n,const unsigned char *value){
    size_t len=strlen(key)+1+n;
    if(len>255 || r->data->size()+len+1>65535)return -65540;
    r->data->push_back((unsigned char)len);
    r->data->insert(r->data->end(),key,key+strlen(key));
    r->data->push_back('=');
    if(n)r->data->insert(r->data->end(),value,value+n);
    return 0;
}
struct Service {
    HANDLE done=CreateEventW(nullptr,FALSE,FALSE,nullptr);
    DWORD result=ERROR_TIMEOUT;
    DNS_SERVICE_REGISTER_REQUEST request{};
    DNS_SERVICE_CANCEL cancel{};
    ~Service(){
        if(request.pServiceInstance)DnsServiceFreeInstance(request.pServiceInstance);
        CloseHandle(done);
    }
};
static void WINAPI completed(DWORD status,void *context,PDNS_SERVICE_INSTANCE instance){
    Service *s=(Service*)context;
    s->result=status;
    if(instance && s->request.pServiceInstance!=instance)DnsServiceFreeInstance(instance);
    SetEvent(s->done);
}
static std::wstring wide(std::string str){
    int length=MultiByteToWideChar(CP_UTF8,0,str.c_str(),-1,nullptr,0);
    std::wstring result(length,0);
    if(length)MultiByteToWideChar(CP_UTF8,0,str.c_str(),-1,result.data(),length);
    if(length)result.pop_back();
    return result;
}
API int WINAPI DNSServiceRegister(Service **out,unsigned,unsigned,const char *name,const char *type,
        const char*,const char*,unsigned short netPort,unsigned short length,const unsigned char *data,void*,void*){
    std::vector<std::wstring> keys,vals;
    std::vector<const wchar_t*> pk,pv;
    for(size_t i=0;i<length;){
        size_t n=data[i++];
        if(i+n>length)return -65540;
        std::string line((const char*)data+i,n);i+=n;
        auto p=line.find('=');
        if(p==std::string::npos)continue;
        keys.push_back(wide(line.substr(0,p)));
        vals.push_back(wide(line.substr(p+1)));
    }
    for(size_t i=0;i<keys.size();i++){pk.push_back(keys[i].c_str());pv.push_back(vals[i].c_str());}
    auto fullname=wide(std::string(name)+"."+type+".local");
    Service *s=new Service;
    auto &req=s->request;
    req.Version=1;
    if(auto idx=getenv("LUMACAST_INTERFACE"))req.InterfaceIndex=strtoul(idx,nullptr,10);
    req.pRegisterCompletionCallback=completed;
    req.pQueryContext=s;
    wchar_t host[256]={};
    DWORD capacity=255;
    GetComputerNameExW(ComputerNameDnsHostname,host,&capacity);
    std::wstring hostname=std::wstring(host)+L".local";
    req.pServiceInstance=DnsServiceConstructInstance(fullname.c_str(),hostname.c_str(),nullptr,nullptr,
        ntohs(netPort),0,0,(DWORD)pk.size(),pk.data(),pv.data());
    if(!req.pServiceInstance){fprintf(stderr,"CAST_INSTANCE %lu\n",GetLastError());fflush(stderr);delete s;return -65537;}
    auto res=DnsServiceRegister(&req,&s->cancel);
    if(res==DNS_REQUEST_PENDING){
        if(WaitForSingleObject(s->done,7500)!=WAIT_OBJECT_0){
            DnsServiceRegisterCancel(&s->cancel);
            fprintf(stderr,"CAST_TIMEOUT\n");fflush(stderr);return -65537;
        }
        res=s->result;
    }
    fprintf(stderr,"CAST_DNS %s %lu %d\n",type,(unsigned long)res,(int)ntohs(netPort));
    fflush(stderr);
    if(res!=ERROR_SUCCESS){delete s;return -65537;}
    *out=s;
    return 0;
}
API void WINAPI DNSServiceRefDeallocate(Service *s){
    if(!s)return;
    auto res=DnsServiceDeRegister(&s->request,&s->cancel);
    if(res==DNS_REQUEST_PENDING&&WaitForSingleObject(s->done,2500)!=WAIT_OBJECT_0)return;
    delete s;
}
