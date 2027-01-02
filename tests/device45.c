#include "device45.h"
#include <assert.h>
#include <stdio.h>

static uint8_t flash[LAYOUT_FLASH_BYTES], buffers[2][UNIT_BYTES], replacement[UNIT_BYTES];
static Navigation nav;
static Volume disk;
static unsigned metadata, writes;

const uint8_t *flash_at(uint32_t offset) {
    assert(offset >= UNIT_BASE && offset < LAYOUT_FLASH_BYTES);
    return flash + offset;
}

static const uint8_t *page(uint32_t offset) {
    assert(offset >= LAYOUT_BASE && offset < UNIT_BASE && !(offset % CONFIG_PAGE));
    return flash + offset;
}

static bool replace(uint32_t offset, const uint8_t *data) {
    assert(offset >= LAYOUT_BASE && offset <= SELECTION_BASE && !(offset % LAYOUT_SECTOR));
    ++metadata;
    memset(flash+offset,0xff,LAYOUT_SECTOR);
    memcpy(flash+offset,data,CONFIG_PAGE);
    return true;
}

static bool load(uint32_t offset, uint8_t *image, uint32_t size) {
    assert(size == UNIT_BYTES);
    memcpy(image,flash_at(offset),size);
    return true;
}

static bool no_console(uint32_t offset, const uint8_t *data, uint32_t n) {
    (void)offset; (void)data; (void)n;
    assert(0);
    return false;
}

bool store_bank(unsigned bank, const uint8_t *data) {
    uint32_t offset;
    if (!restore_destination(&nav,&disk,bank,data,&offset)) return false;
    assert(offset == 0x98000 + bank*32768);
    ++writes;
    memcpy(flash+offset,data,UNIT_BYTES);
    return true;
}

int main(void) {
    NavigationIO io = {{page,replace},load,no_console};
    memset(flash,0xff,sizeof flash);
    for (unsigned i=0; i<45; ++i) memset(flash+UNIT_BASE+i*UNIT_BYTES,i,UNIT_BYTES);
    assert(!nav_start(&nav,io,1,buffers[0],buffers[1],UNIT_BYTES,0));
    const unsigned unexpected[] = {LAYOUT_BASE, SELECTION_BASE-1, SELECTION_BASE, UNIT_BASE-1};
    for (unsigned i=0; i<sizeof unexpected/sizeof *unexpected; ++i) {
        flash[unexpected[i]]=0;
        assert(!provision_standard(io.config) && !metadata);
        flash[unexpected[i]]=0xff;
    }
    assert(provision_standard(io.config) && provision_standard(io.config) && metadata==2);
    assert(nav_start(&nav,io,1,buffers[0],buffers[1],UNIT_BYTES,0));
    assert(nav_request(&nav,COMPAT) && nav_poll(&nav,false,1)==COMPAT);
    assert(!nav_poll(&nav,false,2001) && metadata==3 && !provision_standard(io.config));
    for (unsigned i=0; i<45; ++i) {
        assert(selection_save(io.config,&nav.config,i));
        assert(nav_start(&nav,io,1,buffers[0],buffers[1],UNIT_BYTES,0));
        assert(nav.choice.bank==i && nav.active[0]==i);
        assert(nav_request(&nav,RESTORE) && nav_poll(&nav,false,1)==RESTORE);
        assert(mount_volume(&disk,true,nav.choice.bank));
        assert(disk.header[39]==i && disk.header[40]==0x45);
        memset(replacement,100+i,sizeof replacement);
        assert(disk_write(&disk,HEADER,0,replacement,sizeof replacement));
        uint32_t offset;
        assert(!restore_destination(&nav,&disk,(i+1)%45,disk.image,&offset));
        assert(!restore_destination(&nav,&disk,i,replacement,&offset));
        nav.config.generation++;
        assert(!restore_destination(&nav,&disk,i,disk.image,&offset));
        nav.config.generation--;
        uint8_t root[BLOCK];
        assert(disk_read(&disk,ROOT_LBA,0,root,BLOCK));
        root[54]=12;
        assert(disk_write(&disk,ROOT_LBA,0,root,BLOCK) && writes==i+1);
        assert(!restore_destination(&nav,&disk,i,disk.image,&offset));
        assert(nav_start(&nav,io,1,buffers[0],buffers[1],UNIT_BYTES,0));
        assert(nav_request(&nav,BACKUP) && nav_poll(&nav,false,1)==BACKUP);
        assert(mount_volume(&disk,false,nav.choice.bank));
        assert(disk_read(&disk,HEADER+i*BLOCKS,0,buffers[1],UNIT_BYTES));
        assert(!memcmp(buffers[1],replacement,UNIT_BYTES));
    }
    assert(!provision_standard(io.config) && metadata==48);
    puts("PASS provisioning guards, 45 selections, captured USB restore targets and restart readbacks");
}
