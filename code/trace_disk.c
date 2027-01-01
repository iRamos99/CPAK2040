// Standalone TinyUSB MSC backend. No physical flash address is exposed.
#include <string.h>
#include "trace_store.h"
#include "volume.h"

enum { FAT=2, ROOT=1+2*FAT, DATA=ROOT+1, CLUSTER=4*512, SECTORS=DATA+512*4 };
_Static_assert(sizeof(((Volume *)0)->header)>=DATA*512,"FAT12 header");
static Volume disk;
static const Trace *record;
static const char *status;
Volume *usb_volume(void) { return &disk; }
unsigned capacity(const Volume *v) { (void)v; return SECTORS; }
static void put16(uint8_t *p, unsigned v) { p[0]=v; p[1]=v>>8; }
static void link12(uint8_t *fat, unsigned c, unsigned v) {
    uint8_t *p=fat+3*c/2;
    if(c&1) { p[0]|=v<<4; p[1]=v>>4; }
    else { p[0]=v; p[1]=v>>8; }
}
static void entry(uint8_t *p, const char *name, unsigned cluster, unsigned size) {
    memcpy(p,name,11);
    p[11]=1;
    put16(p+24,0x21);
    put16(p+26,cluster);
    put16(p+28,size);
    put16(p+30,size>>16);
}
void trace_mount(const Trace *t, bool empty) {
    record=t;
    status=t ? "Trace ready. Extract TRACE.BIN before further tests.\r\n" :
        empty ? "Empty. Ready for one console capture. Eject and disconnect USB first.\r\n" :
                "Occupied or incomplete. Capture locked. Do not format.\r\n";
    memset(&disk,0,sizeof disk);
    uint8_t *b=disk.header, *fat=b+512, *root=b+ROOT*512;
    memcpy(b,"\xeb\x3c\x90" "MSDOS5.0",11);
    put16(b+11,512);
    b[13]=4;
    put16(b+14,1);
    b[16]=2;
    put16(b+17,16);
    put16(b+19,SECTORS);
    b[21]=0xf8;
    put16(b+22,FAT);
    b[24]=b[26]=1;
    b[36]=0x80;
    b[38]=0x29;
    if(t) memcpy(b+39,&t->header.checksum,4);
    else put16(b+39,empty?0x5201:0x5202);
    memcpy(b+43,"CPAKTRACE  FAT12   ",19);
    put16(b+510,0xaa55);
    memcpy(root,b+43,11);
    root[11]=8;
    entry(root+32,"STATUS  TXT",2,strlen(status));
    link12(fat,0,0xff8);
    link12(fat,1,0xfff);
    link12(fat,2,0xfff);
    if(t) {
        entry(root+64,"TRACE   BIN",3,sizeof *t);
        unsigned end=3+(sizeof *t-1)/CLUSTER;
        for(unsigned c=3;c<=end;c++) link12(fat,c,c==end?0xfff:c+1);
    }
    memcpy(fat+FAT*512,fat,FAT*512);
}

bool disk_read(const Volume *v,uint32_t lba,uint32_t offset,void *out,uint32_t n) {
    if(v!=&disk || v->ejected || !out || !n || lba>=SECTORS || offset>=512) return false;
    unsigned pos=lba*512+offset;
    if(n>SECTORS*512-pos) return false;
    uint8_t *dst=out;
    memset(dst,0,n);
    const uint8_t *source[]={disk.header,(const uint8_t *)status,(const uint8_t *)record};
    unsigned begin[]={0,DATA*512,DATA*512+CLUSTER};
    unsigned size[]={DATA*512,strlen(status),record?sizeof *record:0};
    for(unsigned i=0;i<3;i++) {
        unsigned a=pos>begin[i]?pos:begin[i];
        unsigned b=pos+n<begin[i]+size[i]?pos+n:begin[i]+size[i];
        if(a<b) memcpy(dst+(a-pos),source[i]+(a-begin[i]),b-a);
    }
    return true;
}
bool disk_write(Volume *v,uint32_t lba,uint32_t offset,const uint8_t *in,uint32_t n) {
    (void)v; (void)lba; (void)offset; (void)in; (void)n;
    return false;
}
