/* GPL-3.0-or-later. LumaCast Windows video presentation. */
#pragma once
#include <windows.h>
#include <stdio.h>
#include <math.h>

#define CAST_GPU "d3d11upload ! d3d11convert name=castflip ! video/x-raw(memory:D3D11Memory) ! "
typedef struct {
    GWeakRef sink;
    volatile LONG *view;
    int last;
    HWND hwnd;
    double ratio;
} CastRotation;

static BOOL CALLBACK cast_window(HWND h, LPARAM param) {
    DWORD pid;
    GetWindowThreadProcessId(h,&pid);
    if(pid!=GetCurrentProcessId() || !IsWindowVisible(h) || GetWindow(h,GW_OWNER))return TRUE;
    WCHAR title[128],cls[128];
    GetWindowTextW(h,title,128);
    GetClassNameW(h,cls,128);
    if(wcsstr(title,L"Direct3D11") || wcsstr(title,L"LumaCast") || wcsstr(cls,L"GstD3D11")){
        *(HWND*)param=h;
        return FALSE;
    }
    return TRUE;
}

// Fit the client area on the current monitor once per aspect change.
// Do not override manual sizing, maximization or Alt+Enter.
static void cast_fit(CastRotation *state, GstElement *sink) {
    GstPad *pad=gst_element_get_static_pad(sink,"sink");
    GstCaps *caps=gst_pad_get_current_caps(pad);
    gst_object_unref(pad);
    if(!caps)return;
    const GstStructure *s=gst_caps_get_structure(caps,0);
    gint w=0,h=0,n=1,d=1;
    gst_structure_get_int(s,"width",&w);
    gst_structure_get_int(s,"height",&h);
    gst_structure_get_fraction(s,"pixel-aspect-ratio",&n,&d);
    gst_caps_unref(caps);
    if(w<1||h<1||n<1||d<1)return;
    double ratio=(double)w*n/((double)h*d);
    if(ratio<0.1||ratio>10)return;
    if(state->hwnd && IsWindow(state->hwnd) && fabs(state->ratio-ratio)<0.002)return;
    HWND window=NULL;
    EnumWindows(cast_window,(LPARAM)&window);
    if(!window || IsZoomed(window) || IsIconic(window))return;
    DWORD style=GetWindowLongW(window,GWL_STYLE);
    if(!(style & WS_CAPTION))return;
    RECT outer,client;
    MONITORINFO mi={.cbSize=sizeof(mi)};
    if(!GetMonitorInfoW(MonitorFromWindow(window,MONITOR_DEFAULTTONEAREST),&mi) ||
       !GetWindowRect(window,&outer)||!GetClientRect(window,&client))return;
    RECT work=mi.rcWork;
    int dx=outer.right-outer.left-client.right,dy=outer.bottom-outer.top-client.bottom;
    int maxw=(work.right-work.left)*94/100-dx,maxh=(work.bottom-work.top)*94/100-dy;
    if(maxw<=0||maxh<=0)return;
    int ch=MIN(maxh,(int)(maxw/ratio+0.5));
    int cw=(int)(ch*ratio+0.5);
    int ww=cw+dx,wh=ch+dy;
    int x=CLAMP((outer.left+outer.right-ww)/2,work.left,work.right-ww);
    int y=CLAMP((outer.top+outer.bottom-wh)/2,work.top,work.bottom-wh);
    if(SetWindowPos(window,NULL,x,y,ww,wh,SWP_NOZORDER|SWP_NOACTIVATE|SWP_ASYNCWINDOWPOS)){
        state->hwnd=window;
        state->ratio=ratio;
        SetWindowTextW(window,L"LumaCast  \x2014  iPhone");
    }
}
static gboolean cast_direction(gpointer opaque) {
    CastRotation *state=opaque;
    GstElement *sink=g_weak_ref_get(&state->sink);
    if(!sink){
        g_weak_ref_clear(&state->sink);
        UnmapViewOfFile((void*)state->view);
        g_free(state);
        return G_SOURCE_REMOVE;
    }
    int direction=*state->view & 3;
    if(direction!=state->last){
        GstElement *parent=(GstElement*)gst_object_get_parent(GST_OBJECT(sink));
        GstElement *flip=parent?gst_bin_get_by_name(GST_BIN(parent),"castflip"):NULL;
        if(flip){
            // Auto follows orientation tags. The transform swaps width and
            // height before presentation, so the sink never rotates twice.
            int applied=-1;
            g_object_set(flip,"video-direction",direction?direction:8,NULL);
            g_object_get(flip,"video-direction",&applied,NULL);
            if(applied==(direction?direction:8)){
                state->last=direction;
                fprintf(stderr,"CAST_ROTATION %d\n",direction);
                fflush(stderr);
            }
            gst_object_unref(flip);
        }
        if(parent)gst_object_unref(parent);
    }
    cast_fit(state,sink);
    gst_object_unref(sink);
    return G_SOURCE_CONTINUE;
}
static void cast_bind(GstElement *pipeline,const char *codec){
    const char *name=getenv("LUMACAST_ROTATION");
    if(!name)return;
    HANDLE map=OpenFileMappingA(FILE_MAP_READ,FALSE,name);
    if(!map)return;
    volatile LONG *view=MapViewOfFile(map,FILE_MAP_READ,0,0,sizeof(LONG));
    CloseHandle(map);
    if(!view)return;
    gchar *id=g_strdup_printf("d3d11videosink_%s",codec);
    GstElement *sink=gst_bin_get_by_name(GST_BIN(pipeline),id);
    g_free(id);
    if(!sink){UnmapViewOfFile((void*)view);return;}
    CastRotation *state=g_new0(CastRotation,1);
    state->view=view;
    state->last=-1;
    g_weak_ref_init(&state->sink,sink);
    cast_direction(state);
    g_timeout_add(120,cast_direction,state);
    gst_object_unref(sink);
}
