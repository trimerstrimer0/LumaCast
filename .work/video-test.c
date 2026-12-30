#include <stdio.h>
#include <gst/gst.h>
#include <gst/app/gstappsrc.h>
#include <gst/app/gstappsink.h>
#include "UxPlay-1.73.7/renderers/lumacast_video.h"

int main(void){
    gst_init(NULL,NULL);
    GError *err=NULL;
    GstElement *p=gst_parse_launch("appsrc name=in format=time ! videoconvert ! " CAST_GPU "d3d11download ! video/x-raw,format=BGRA ! appsink name=out sync=false",&err);
    if(err){puts(err->message);return 1;}
    GstElement *src=gst_bin_get_by_name(GST_BIN(p),"in");
    GstElement *out=gst_bin_get_by_name(GST_BIN(p),"out");
    GstElement *flip=gst_bin_get_by_name(GST_BIN(p),"castflip");
    gst_element_set_state(p,GST_STATE_PLAYING);
    int modes[]={0,0,1,2,3,0,0};
    int failed=0;
    for(int step=0;step<7;step++){
        int r=modes[step];
        int w=step==0||step==6?240:520, h=760-w;
        g_object_set(flip,"video-direction",r?r:8,NULL);
        GstCaps *cap=gst_caps_new_simple("video/x-raw","width",G_TYPE_INT,w,"height",G_TYPE_INT,h,"format",G_TYPE_STRING,"BGRA","pixel-aspect-ratio",GST_TYPE_FRACTION,1,1,"framerate",GST_TYPE_FRACTION,30,1,NULL);
        gst_app_src_set_caps(GST_APP_SRC(src),cap);
        gst_caps_unref(cap);
        for(int j=0;j<3;j++){
           GstBuffer *b=gst_buffer_new_allocate(NULL,w*h*4,NULL);
           GstMapInfo data;
           gst_buffer_map(b,&data,GST_MAP_WRITE);
           for(int y=0;y<h;y++)for(int x=0;x<w;x++){
              guint32 color=0xff000000|((x>=w/2?2:1)+(y>=h/2?2:0))*0x303030;
              ((guint32*)data.data)[y*w+x]=color;
           }
           gst_buffer_unmap(b,&data);
           gst_app_src_push_buffer(GST_APP_SRC(src),b);
           GstSample *sample=gst_app_sink_try_pull_sample(GST_APP_SINK(out),2*GST_SECOND);
           if(!sample){puts("No frame");return 2;}
           const GstStructure *s=gst_caps_get_structure(gst_sample_get_caps(sample),0);
           int cw=0,ch=0;
           gst_structure_get_int(s,"width",&cw);gst_structure_get_int(s,"height",&ch);
           gst_buffer_map(gst_sample_get_buffer(sample),&data,GST_MAP_READ);
           int levels[]={1,3,4,2};
           int level=data.data[(cw*12+12)*4];
           if(j==2){
              printf("%dx%d rotation %d -> %dx%d corner=%d\n",w,h,r,cw,ch,level);
              if(cw!=(r%2?h:w)||ch!=(r%2?w:h)||abs(level-48*levels[r])>2)failed++;
           }
           gst_buffer_unmap(gst_sample_get_buffer(sample),&data);
           gst_sample_unref(sample);
        }
    }
    gst_element_set_state(p,GST_STATE_NULL);
    return failed;
}
