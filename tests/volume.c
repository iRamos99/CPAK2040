#include <assert.h>
#include <stdio.h>
#include "volume.h"

#ifdef CPAK_V02
enum { TEST_BASE = 0x98000, EXPECTED_BLOCKS = 2887, EXPECTED_FAT = 3 };
#define IMAGE ".build/backup45.img"
#else
enum { TEST_BASE = 0xC0000, EXPECTED_BLOCKS = 2566, EXPECTED_FAT = 2 };
#define IMAGE ".build/backup.img"
#endif

static Volume v;
static uint8_t flash[FLASH_BYTES], disk[(HEADER+FILE_COUNT*BLOCKS)*BLOCK], root[BLOCK];
static unsigned writes, target;
const uint8_t *flash_at(uint32_t offset) {
    assert(offset >= TEST_BASE && offset < FLASH_BYTES);
    return flash+offset;
}
bool store_bank(unsigned bank, const uint8_t *image) {
    uint32_t off;
    assert(bank == target && bank < FILE_COUNT);
    off = TEST_BASE + bank*PAK_SIZE;
    ++writes;
    memcpy(flash+off,image,PAK_SIZE);
    return true;
}
static void begin(void) {
    assert(mount_volume(&v,true,target));
    assert(capacity(&v)==EXPECTED_BLOCKS && disk_read(&v,ROOT_LBA,0,root,BLOCK));
    assert(v.header[39]+256u*v.header[40]==RESTORE_SERIAL+target);
    assert(disk_read(&v,HEADER,0,root,1) && root[0]==flash[TEST_BASE+target*PAK_SIZE]);
    assert(disk_read(&v,ROOT_LBA,0,root,BLOCK));
    root[54] = 10;
}
int main(void) {
    for (unsigned i=0;i<FILE_COUNT*PAK_SIZE;++i)
        flash[TEST_BASE+i]=(i/PAK_SIZE*7+i/512+i%251)%256;
    assert(!mount_volume(&v,true,FILE_COUNT));
    assert(mount_volume(&v,false,0) && capacity(&v)==EXPECTED_BLOCKS);
    assert(!disk_write(&v,HEADER,0,root,512));
    assert(disk_read(&v,0,0,disk,sizeof disk));
    assert(!disk_read(&v,EXPECTED_BLOCKS-1,511,root,2) && !disk_read(&v,0,512,root,1));
    assert(!disk_read(&v,UINT32_MAX,0,root,1) && !disk_read(&v,0,0,root,UINT32_MAX));
    FILE *f=fopen(IMAGE,"wb");
    assert(f && fwrite(disk,1,sizeof disk,f)==sizeof disk && fclose(f)==0);
#ifdef CPAK_V02
    uint8_t id[8]={1,2,3,4,5,6,7,8}, invalid[8]={0};
    assert(!mount_maintenance(&v,0,invalid,flash));
    assert(!mount_maintenance(&v,45,id,flash));
    assert(mount_maintenance(&v,44,id,flash) && !v.writable);
    assert(!disk_write(&v,10,0,root,BLOCK) && !writes);
    assert(capacity(&v)==4106 && !disk_read(&v,4105,511,root,2));
    assert(disk_read(&v,4105,511,root,1) && root[0]==flash[FLASH_BYTES-1]);
    uint8_t cross[2];
    assert(disk_read(&v,9,511,cross,2) && cross[0]==0 && cross[1]==flash[0]);
    f=fopen(".build/maintenance.img","wb");
    assert(f);
    for(unsigned i=0;i<capacity(&v);++i) {
        assert(disk_read(&v,i,0,root,BLOCK));
        assert(fwrite(root,1,BLOCK,f)==BLOCK);
    }
    assert(!fclose(f));
    v.ejected=true;
    assert(!disk_read(&v,0,0,root,1));
#endif
    target=2*FILES_PER_FOLDER+2; // F03P03
    begin();
    uint8_t buf[BLOCK];
    assert(disk_read(&v,0,0,buf,BLOCK));
    assert(buf[19]+256*buf[20]==EXPECTED_BLOCKS && buf[22]==EXPECTED_FAT && buf[17]==48);
    buf[37]=1;
    assert(disk_write(&v,0,0,buf,BLOCK));
    assert(disk_read(&v,0,0,buf,BLOCK) && buf[37]==1);
    buf[37]=0;
    assert(disk_write(&v,0,0,buf,BLOCK));
    assert(disk_read(&v,ROOT_LBA,0,buf,BLOCK));
    buf[50]=33;
    assert(disk_write(&v,ROOT_LBA,0,buf,BLOCK) && !v.failed && !writes);
    // Event 51 showed WRITE10 at LBA 3 for three sectors. Exercise both
    // the whole request and the sector-sized callbacks used by TinyUSB.
    uint8_t dir[ROOT_BLOCKS*BLOCK];
    assert(disk_read(&v,ROOT_LBA,0,dir,sizeof dir));
    dir[54]=7;
    dir[64]=0xe5;
    dir[BLOCK]=0xe5;
    memcpy(dir+2*BLOCK,"TEMP    TMP",11);
    assert(disk_write(&v,ROOT_LBA,0,dir,sizeof dir));
    dir[46]=42;
    dir[BLOCK+32]=0xe5;
    dir[2*BLOCK]=0xe5;
    for (unsigned i=0;i<ROOT_BLOCKS;i++)
        assert(disk_write(&v,ROOT_LBA+i,0,dir+i*BLOCK,BLOCK));
    assert(!v.failed && !writes && !v.covered);
    assert(!memcmp(v.header+ROOT_LBA*BLOCK,dir,sizeof dir));
    memcpy(dir+64,"ALIAS   MPK",11);
    dir[64+26]=2;
    assert(!disk_write(&v,ROOT_LBA,0,dir,sizeof dir));
    assert(!v.failed && !writes && !v.covered);
    assert(disk_read(&v,HEADER,0,buf,BLOCK));
    assert(!memcmp(buf,flash+TEST_BASE+target*PAK_SIZE,BLOCK));
    for (unsigned c=18;c<FILE_COUNT*16+2;++c) {
        const uint8_t *p=v.header+BLOCK+c*3/2;
        assert((((p[0]+p[1]*256)>>((c%2)*4))&4095)==0xff7);
    }
    for (unsigned i=HEADER+BLOCKS;i<DISK_BLOCKS;++i) {
        assert(disk_read(&v,i,0,buf,BLOCK));
        for (unsigned j=0;j<BLOCK;++j) assert(!buf[j]);
    }
    assert(!disk_write(&v,HEADER+BLOCKS,0,disk,1) && !writes);
    begin();
    assert(disk_write(&v,HEADER,0,disk,100));
    volume_reconfigured(&v);
    assert(v.failed && !disk_write(&v,HEADER,100,disk,10) && !writes);
    begin();
    volume_reconfigured(&v);
    assert(!v.failed);
    v.ejected = true;
    assert(!disk_write(&v,HEADER,100,disk,10) && !disk_read(&v,0,0,root,1));
    begin();
    assert(!v.covered && !writes);
    assert(!disk_read(&v,DISK_BLOCKS,0,root,1) && !disk_write(&v,HEADER+BLOCKS-1,511,disk,2));
    begin();
    assert(disk_write(&v,HEADER,0,disk,PAK_SIZE-1));
    assert(disk_write(&v,HEADER,0,disk,1));
    assert(!disk_write(&v,ROOT_LBA,0,root,512));
    begin();
    assert(disk_write(&v,HEADER,0,disk,1) && !disk_write(&v,HEADER,0,disk+1,1));
    begin();
    assert(disk_write(&v,HEADER,0,disk,PAK_SIZE));
    assert(disk_write(&v,ROOT_LBA,0,v.header+ROOT_LBA*BLOCK,512) && !writes);
    root[60] = 1;
    assert(!disk_write(&v,ROOT_LBA,0,root,512) && !writes);
    for (target=0;target<FILE_COUNT;++target) {
        begin();
        assert(disk_read(&v,ROOT_LBA,0,dir,sizeof dir));
        dir[54]=7;
        assert(disk_write(&v,ROOT_LBA,0,dir,sizeof dir));
        for (int i=63;i>=0;--i) {
            assert(disk_write(&v,HEADER+i,17,disk+i*512+17,495));
            assert(disk_write(&v,HEADER+i,0,disk+i*512,17));
            assert(disk_write(&v,HEADER+i,0,disk+i*512,512));
        }
        dir[64]=0xe5;
        assert(disk_write(&v,ROOT_LBA,0,dir,sizeof dir) && writes==target);
        dir[54]=10;
        for (unsigned i=0;i<ROOT_BLOCKS;i++)
            assert(disk_write(&v,ROOT_LBA+i,0,dir+i*BLOCK,BLOCK));
#ifdef CPAK_V02
        // Windows can flush the three root sectors again after the commit.
        assert(disk_write(&v,ROOT_LBA,0,dir,sizeof dir));
        dir[54]++;
        for (unsigned i=0;i<ROOT_BLOCKS;i++)
            assert(disk_write(&v,ROOT_LBA+i,0,dir+i*BLOCK,BLOCK));
        assert(!disk_write(&v,HEADER,0,disk,BLOCK));
        assert(!disk_write(&v,ROOT_LBA,0,dir,BLOCK-1));
        assert(!disk_write(&v,ROOT_LBA,0,dir,sizeof dir+BLOCK));
        assert(!disk_write(&v,1,0,dir,BLOCK));
        for (unsigned i=0;i<64;i++) {
            if ((i>=44 && i<52) || (i>=54 && i<58)) continue;
            dir[i]^=1;
            assert(!disk_write(&v,ROOT_LBA,0,dir,BLOCK));
            dir[i]^=1;
        }
        assert(writes==target+1);
#else
        assert(!disk_write(&v,ROOT_LBA,0,root,512) && writes==target+1);
#endif
        for (unsigned i=0;i<FILE_COUNT;++i)
            assert(!memcmp(flash+TEST_BASE+i*PAK_SIZE,
                i<=target ? disk : disk+HEADER*BLOCK+i*PAK_SIZE,PAK_SIZE));
    }
    printf("PASS %u-bank disk bounds, reset, eject, write isolation and restore coverage\n",FILE_COUNT);
}
