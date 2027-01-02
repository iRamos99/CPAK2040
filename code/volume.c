#include "volume.h"
#ifdef CPAK_USB_LAYOUT
#include "batch.h"
#endif

_Static_assert(PAK_SIZE % (BLOCK * SPC) == 0 && FILE_COUNT * CHAIN < 4085 &&
               DISK_BLOCKS <= UINT16_MAX && sizeof VOLUME_LABEL == 12, "FAT12 geometry");

void volume_reconfigured(Volume *v) {
    if (v->writable && v->covered && !v->committed) v->failed = true;
}

static void put16(uint8_t *p, unsigned value) {
    p[0] = value;
    p[1] = value >> 8;
}

static void link_cluster(uint8_t *fat, unsigned id, unsigned next) {
    uint8_t *p = fat + id * 3 / 2;
    if (id & 1) {
        p[0] |= next << 4;
        p[1] = next >> 4;
    } else {
        p[0] = next;
        p[1] = next >> 8;
    }
}

#ifdef CPAK_V02
// The maintenance disk is a different, read-only FAT12 volume. A single
// cluster holds the report. The rest maps the exact physical flash image.
enum {
    MPK_CLUSTERS = EXTRA_FILES ? FILE_COUNT*CHAIN : 0,
    SNAP_CLUSTERS = MPK_CLUSTERS + 1 + FLASH_BYTES / (BLOCK * SPC),
    SNAP_FAT = ((SNAP_CLUSTERS + 2)*3 + 2*BLOCK - 1)/(2*BLOCK),
    SNAP_ROOT = 1 + SNAP_FAT, SNAP_DATA = SNAP_ROOT + (EXTRA_FILES ? ROOT_BLOCKS : 1),
    SNAP_BLOCKS = SNAP_DATA + SNAP_CLUSTERS * SPC
};
_Static_assert(SNAP_DATA <= (unsigned)HEADER && SNAP_CLUSTERS < 4085 &&
               FLASH_BYTES % (BLOCK*SPC) == 0, "snapshot FAT12 geometry");

static void word32(uint8_t *p, uint32_t value) {
    put16(p,value);
    put16(p+2,value>>16);
}

static uint32_t crc32_bytes(const uint8_t *bytes, unsigned length) {
    uint32_t crc=UINT32_MAX;
    for (unsigned i=0; i<length; ++i) {
        crc ^= bytes[i];
        for (unsigned bit=0;bit<8;++bit)
            crc=(crc>>1)^((crc&1u)?0xedb88320u:0u);
    }
    return ~crc;
}

bool mount_maintenance(Volume *v, unsigned selected, const uint8_t id[8], const uint8_t *flash) {
    if (!mount_volume(v,false,selected)) return false;
    if (!flash || !id || !memcmp(id,"\0\0\0\0\0\0\0\0",8) ||
        !memcmp(id,"\xff\xff\xff\xff\xff\xff\xff\xff",8)) {
        v->ejected=true;
        return false;
    }
    v->snapshot=flash;
    v->data=SNAP_DATA;
    uint8_t *boot=v->header, *fat=boot+BLOCK, *root=boot+SNAP_ROOT*BLOCK;
    unsigned files=EXTRA_FILES?FILE_COUNT:0;
#ifdef CPAK_UNIFIED
    word32(boot+39,0x4601);
    memcpy(boot+43,"CPAK46USB  ",11);
    memcpy(root,boot+43,11);
#else
    memset(fat,0,sizeof v->header-BLOCK);
    put16(boot+17,DIR_PER_BLOCK);
    put16(boot+19,SNAP_BLOCKS);
    put16(boot+22,SNAP_FAT);
    word32(boot+39,0x4401);
    memcpy(boot+43,"CPAK44READ ",11);
    memcpy(root,boot+43,11);
    root[11]=8;
    link_cluster(fat,0,0xff8);
    link_cluster(fat,1,0xfff);
#endif
#ifdef CPAK_USB_LAYOUT
    Configuration c;
    unsigned actual;
    if(!batch_layout_state(flash,&c,&actual) || actual!=selected) {
        v->ejected=true;
        return false;
    }
    memset(fat,0,FAT_BLOCKS*BLOCK);
    memset(root+32,0,ROOT_BLOCKS*BLOCK-32);
    link_cluster(fat,0,0xff8);
    link_cluster(fat,1,0xfff);
    files=0;
    if(!batch_pending(flash)) {
        for(unsigned folder=0;folder<LAYOUT_FOLDERS;folder++) {
            for(unsigned index=0;index<FOLDER_UNITS;index++) {
                PackSpan pack;
                if(!layout_pack(&c.layout,folder,index,&pack)) continue;
                uint8_t *entry=root+32*(++files);
                memcpy(entry,"F01P01  MPK",11);
                entry[2]+=folder;
                entry[5]+=index;
                entry[11]=0x21;
                put16(entry+24,0x21);
                const unsigned start=2+pack.first*CHAIN, length=pack.span*CHAIN;
                put16(entry+26,start);
                word32(entry+28,pack.span*UNIT_BYTES);
                for(unsigned i=0;i<length;i++)
                    link_cluster(fat,start+i,i+1==length?0xfff:start+i+1);
            }
        }
    } else {
        for(unsigned cluster=2;cluster<MPK_CLUSTERS+2;cluster++) link_cluster(fat,cluster,0xff7);
    }
#endif
    link_cluster(fat,MPK_CLUSTERS+2,0xfff);
    for(unsigned c=MPK_CLUSTERS+3;c<=SNAP_CLUSTERS+1;++c)
        link_cluster(fat,c,c==SNAP_CLUSTERS+1 ? 0xfff : c+1);
    for(unsigned i=0;i<2;++i) {
        uint8_t *entry=root+32*(i+1+files);
        memcpy(entry,i?"FLASH   BIN":"DEVICE  BIN",11);
        entry[11]=0x21;
        put16(entry+24,0x21);
        put16(entry+26,MPK_CLUSTERS+i+2);
        word32(entry+28,i?FLASH_BYTES:64);
    }
    uint8_t *r=v->image;
    memcpy(r,EXTRA_FILES?"CPAK46U1":"CPAK44A1",8);
    memcpy(r+8,id,8);
    word32(r+16,FLASH_BYTES);
    word32(r+20,UNIT_BASE);
    word32(r+24,UNIT_BYTES);
    word32(r+28,TOTAL_UNITS);
#ifdef CPAK_USB_LAYOUT
    word32(r+32,c.generation);
#else
    word32(r+32,1); // standard layout generation
#endif
    word32(r+36,selected);
    word32(r+40,crc32_bytes(flash,FLASH_BYTES));
#ifdef CPAK_USB_LAYOUT
    word32(r+44,15); // snapshot, MPK views, HID batch, layout update
#else
    word32(r+44,EXTRA_FILES?7:1); // snapshot, MPK views, HID batch
#endif
    word32(r+60,crc32_bytes(r,60));
    return true;
}
#endif

unsigned capacity(const Volume *v) {
#ifdef CPAK_V02
    if (v->snapshot) return SNAP_BLOCKS;
#endif
    (void)v;
    return DISK_BLOCKS;
}

bool mount_volume(Volume *v, bool writable, unsigned target) {
    memset(v, 0, sizeof *v);
#ifdef CPAK_UNIFIED
    if (writable) { v->ejected=true; return false; }
#endif
    if (target >= FILE_COUNT) {
        v->ejected = true;
        return false;
    }
    v->target = target;
    v->writable = writable;
    // Keep the working backup geometry when Windows reuses the same USB ID.
    unsigned fatsz = FAT_BLOCKS;
    unsigned rootsz = ROOT_BLOCKS;
    v->data = 1 + fatsz + rootsz;
    uint8_t *boot = v->header, *fat = boot + BLOCK, *root = fat + fatsz * BLOCK;
    memcpy(boot, "\xeb\x3c\x90" "MSDOS5.0", 11);
    put16(boot + 11, BLOCK);
    boot[13] = SPC;
    boot[14] = boot[16] = 1;
    put16(boot + 17, rootsz * DIR_PER_BLOCK);
    put16(boot + 19, capacity(v));
    boot[21] = 0xf8;
    put16(boot + 22, fatsz);
    boot[24] = boot[26] = 1;
    boot[36] = 0x80;
    boot[38] = 0x29;
    put16(boot + 39, writable ? RESTORE_SERIAL + target : BACKUP_SERIAL);
    memcpy(boot + 43, VOLUME_LABEL "FAT12   ", 19);
    put16(boot + 510, 0xaa55);
    memcpy(root, boot + 43, 11);
    root[11] = 8;
    link_cluster(fat, 0, 0xff8);
    link_cluster(fat, 1, 0xfff);
    for (unsigned i = 0; i < (writable ? 1 : FILE_COUNT); ++i) {
        uint8_t *entry = root + (i + 1) * 32;
        memcpy(entry, writable ? "MEMPAK  MPK" : "F01P01  MPK", 11);
        if (!writable) {
            entry[2] += i / FILES_PER_FOLDER;
            entry[5] += i % FILES_PER_FOLDER;
        }
        entry[11] = EXTRA_FILES ? 0x21 : 0x20;
        put16(entry + 24, 0x21);
        unsigned first = 2 + i * CHAIN;
        put16(entry + 26, first);
        put16(entry + 28, PAK_SIZE);
        for (unsigned j = 0; j < CHAIN; ++j)
            link_cluster(fat, first + j, j + 1 == CHAIN ? 0xfff : first + j + 1);
    }
    // FAT12 bad-cluster markers exclude the virtual padding from allocation.
    if (writable) {
        for (unsigned c = 2 + CHAIN; c < 2 + FILE_COUNT * CHAIN; ++c)
            link_cluster(fat, c, 0xff7);
    }
    return true;
}

static bool valid(const Volume *v, uint32_t lba, uint32_t offset, uint32_t n) {
    return !v->ejected && lba < capacity(v) && offset < BLOCK && n &&
           n <= (capacity(v) - lba) * BLOCK - offset;
}

bool disk_read(const Volume *v, uint32_t lba, uint32_t offset, void *out, uint32_t n) {
#ifdef CPAK_UNIFIED
    if (!v->snapshot) return false;
#endif
    if (!valid(v,lba,offset,n)) return false;
    uint32_t pos = lba * BLOCK + offset, start = v->data * BLOCK;
    uint8_t *dst = out;
    while (n) {
        uint32_t take, base;
        const uint8_t *src;
        if (pos < start) {
            take = start - pos;
            src = v->header + pos;
#ifdef CPAK_V02
#ifdef CPAK_UNIFIED
        } else if (pos-start<FILE_COUNT*UNIT_BYTES) {
            src=v->snapshot+UNIT_BASE+(pos-start);
            take=FILE_COUNT*UNIT_BYTES-(pos-start);
#endif
        } else if (v->snapshot) {
            unsigned within=pos-start-MPK_CLUSTERS*SPC*BLOCK;
            if(within<SPC*BLOCK) {
                src=v->image+within;
                take=SPC*BLOCK-within;
            } else {
                within-=SPC*BLOCK;
                if (within>=FLASH_BYTES) return false;
                src=v->snapshot+within;
                take=FLASH_BYTES-within;
            }
#endif
        } else if (v->writable && pos - start >= PAK_SIZE) {
            memset(dst,0,n);
            return true;
        } else {
            unsigned bank = v->writable ? v->target : (pos - start) / PAK_SIZE;
#ifdef CPAK_V02
            static const Layout standard = {{255,255,255,255,255},1};
            if (!layout_range(&standard,bank,0,UNIT_BYTES,&base)) return false;
#else
            if (!bank_offset(bank,&base)) return false;
#endif
            unsigned within = (pos - start) % PAK_SIZE;
            take = PAK_SIZE - within;
            src = flash_at(base + within);
            if (!src) return false;
        }
        if (take > n) take = n;
        memcpy(dst,src,take);
        dst += take;
        pos += take;
        n -= take;
    }
    return true;
}

#ifdef CPAK_UNIFIED
bool disk_write(Volume *v,uint32_t lba,uint32_t offset,const uint8_t *in,uint32_t n) {
    (void)v; (void)lba; (void)offset; (void)in; (void)n;
    return false;
}
#else
// Explorer may write all three directory sectors just to touch timestamps
// or create/remove a zero-length entry. Only MEMPAK may own data clusters.
static bool directory_write(Volume *v, unsigned lba, const uint8_t *in, unsigned n) {
    uint8_t *old = v->header + lba * BLOCK;
    if (n % BLOCK) return false;
    bool first = lba == ROOT_LBA;
    if (first) {
        // Preserve label, file name, attributes, cluster words and size.
        // Bytes 12..19 and 22..25 in each entry are case and time fields.
        for (unsigned i = 0; i < 64; i += 32) {
            if (memcmp(old+i,in+i,12) || memcmp(old+i+20,in+i+20,2) ||
                memcmp(old+i+26,in+i+26,6)) return false;
        }
    }
    for (unsigned i = first ? 64 : 0; i < n; i += 32) {
        const uint8_t *entry = in+i;
        if (!entry[0] || entry[0] == 0xe5 || entry[11] == 0x0f) continue;
        if (entry[20] || entry[21] || memcmp(entry+26,"\0\0\0\0\0\0",6) ||
            !memcmp(entry,"MEMPAK  MPK",11)) return false;
    }
    // Never use unrelated directory activity as a completion signal.
    if (first && v->covered && memcmp(old+54,in+54,4)) {
        if (v->covered != PAK_SIZE || !store_bank(v->target,v->image)) return false;
        v->committed = true;
    }
    memcpy(old,in,n);
    return true;
}

// Only fixed-chain in-place replacement is supported. An ambiguous write
// after staging starts invalidates the attempt to prevent combining images.
bool disk_write(Volume *v, uint32_t lba, uint32_t offset, const uint8_t *in, uint32_t n) {
    if (!v->writable || v->failed) return false;
    if (!valid(v,lba,offset,n)) goto reject;
#ifdef CPAK_V02
    // Once flash is verified, service only root replays and MEMPAK's
    // case/time fields in RAM. Never re-enter staging or store_bank.
    if (v->committed) {
        if (lba < ROOT_LBA || lba >= HEADER || offset || n % BLOCK ||
            n > (HEADER - lba) * BLOCK) return false;
        uint8_t *old = v->header + lba * BLOCK;
        if (lba != ROOT_LBA) return !memcmp(old,in,n);
        if (memcmp(old,in,44) || memcmp(old+52,in+52,2) ||
            memcmp(old+58,in+58,n-58)) return false;
        memcpy(old+44,in+44,8);
        memcpy(old+54,in+54,4);
        return true;
    }
#else
    // TinyUSB delivers a multi-sector WRITE10 one sector at a time. Allow
    // unchanged trailing directory sectors while waiting for the reset.
    if (v->committed)
        return lba > ROOT_LBA && lba < HEADER && !offset && n == BLOCK &&
               !memcmp(v->header+lba*BLOCK,in,BLOCK);
#endif
    if (lba < v->data) {
        uint8_t *old = v->header + lba * BLOCK + offset;
        if (n > (v->data - lba) * BLOCK - offset) goto reject;
        if (!memcmp(old,in,n)) return true;
        // Windows may toggle FAT12 dirty/status bits on mount. Mirror only
        // these bits in SRAM. A status update can never commit an image.
        if (!lba && offset <= 37 && n > 37 - offset && n <= BLOCK - offset) {
            unsigned i = 37 - offset;
            if (!memcmp(old,in,i) && !((old[i] ^ in[i]) & ~3u) &&
                !memcmp(old+i+1,in+i+1,n-i-1)) {
                old[i] = in[i];
                return true;
            }
        }
        if (lba >= ROOT_LBA && !offset && directory_write(v,lba,in,n)) return true;
        goto reject;
    }
    unsigned pos = (lba - v->data) * BLOCK + offset;
    if (pos >= PAK_SIZE || n > PAK_SIZE - pos) goto reject;
    for (unsigned i = 0; i < n; ++i, ++pos) {
        uint8_t mask = 1u << (pos % 8);
        uint8_t *byte = &v->seen[pos / 8];
        if (*byte & mask) {
            if (v->image[pos] != in[i]) goto reject;
        } else {
            *byte |= mask;
            v->image[pos] = in[i];
            ++v->covered;
        }
    }
    return true;
reject:
    if (v->covered || lba >= v->data) v->failed = true;
    return false;
}
#endif
