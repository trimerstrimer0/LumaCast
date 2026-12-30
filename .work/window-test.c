#include <stdio.h>
#include <gst/gst.h>
#include <gst/app/gstappsrc.h>
#include "UxPlay-1.73.7/renderers/lumacast_video.h"
static BOOL CALLBACK dump(HWND h,LPARAM l){
 DWORD pid;GetWindowThreadProcessId(h,&pid);
 if(pid==GetCurrentProcessId()){
    char title[128],cls[128]; GetWindowTextA(h,title,128);GetClassNameA(h,cls,128);
    printf("%s %s visible=%d\n",title,cls,IsWindowVisible(h));
 }
 return TRUE;
}
int main(void){
    gst_init(NULL,NULL);
    char name[64];sprintf(name,"Local\\LumaCastVideoTest%lu",GetCurrentProcessId());
    HANDLE map=CreateFileMappingA(INVALID_HANDLE_VALUE,NULL,PAGE_READWRITE,0,512,name);
    volatile LONG *view=MapViewOfFile(map,FILE_MAP_WRITE,0,0,512);
    _putenv_s("LUMACAST_ROTATION",name);
    GError *err=NULL;
    GstElement *p=gst_parse_launch("appsrc name=in format=time ! videoconvert ! " CAST_GPU "d3d11videosink name=d3d11videosink_h264 sync=false",&err);
    if(err){puts(err->message);return 1;}
    GstElement *src=gst_bin_get_by_name(GST_BIN(p),"in");
    cast_bind(p,"h264");
    gst_element_set_state(p,GST_STATE_PLAYING);
    int modes[]={0,0,1,2,3,0,0};
    int failed=0;
    for(int step=0;step<7;step++){
        int r=modes[step];*view=r;
        int w=step==0||step==6?240:520,h=760-w;
        GstCaps *cap=gst_caps_new_simple("video/x-raw","width",G_TYPE_INT,w,"height",G_TYPE_INT,h,"format",G_TYPE_STRING,"I420","pixel-aspect-ratio",GST_TYPE_FRACTION,1,1,"framerate",GST_TYPE_FRACTION,30,1,NULL);
        gst_app_src_set_caps(GST_APP_SRC(src),cap);gst_caps_unref(cap);
        for(int i=0;i<20;i++){
           GstBuffer *b=gst_buffer_new_allocate(NULL,w*h*3/2,NULL);
           gst_buffer_memset(b,0,128,w*h*3/2);
           gst_app_src_push_buffer(GST_APP_SRC(src),b);
           g_main_context_iteration(NULL,FALSE);Sleep(32);
        }
        HWND win=NULL;EnumWindows(cast_window,(LPARAM)&win);
        if(!win){EnumWindows(dump,0);puts("no window");return 2;}
        RECT c;GetClientRect(win,&c);
        printf("input=%dx%d angle=%d client=%ldx%ld\n",w,h,r*90,c.right,c.bottom);
        if(c.bottom<=0 || fabs((double)c.right/c.bottom-(r%2?(double)h/w:(double)w/h))>0.01)failed++;
    }
    gst_element_set_state(p,GST_STATE_NULL);return failed;
}
