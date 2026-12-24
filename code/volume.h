#pragma once
#include "pak.h"
#ifdef CPAK_V02
#include "layout.h"
enum { FILE_COUNT = TOTAL_UNITS, FILES_PER_FOLDER = FOLDER_UNITS,
       BACKUP_SERIAL = 0x2045, RESTORE_SERIAL = 0x4500 };
#define VOLUME_LABEL "CPAK2040V2 "
_Static_assert((unsigned)PAK_SIZE == UNIT_BYTES, "standard packs only");
#else
enum { FILE_COUNT = BANKS, FILES_PER_FOLDER = PACKS_PER_FOLDER,
       BACKUP_SERIAL = 0x2040, RESTORE_SERIAL = 0x4000 };
#define VOLUME_LABEL "CPAK2040   "
#endif
enum {
    BLOCK = 512, SPC = 4, BLOCKS = PAK_SIZE / BLOCK, CHAIN = BLOCKS / SPC,
    DIR_PER_BLOCK = BLOCK / 32,
#ifdef CPAK_UNIFIED
    EXTRA_FILES = 2, EXTRA_CLUSTERS = 1 + FLASH_BYTES / (BLOCK * SPC),
#else
    EXTRA_FILES = 0, EXTRA_CLUSTERS = 0,
#endif
    FAT_BLOCKS = ((FILE_COUNT * CHAIN + EXTRA_CLUSTERS + 2) * 3 + 2 * BLOCK - 1) / (2 * BLOCK),
    ROOT_BLOCKS = (FILE_COUNT + EXTRA_FILES + 1 + DIR_PER_BLOCK - 1) / DIR_PER_BLOCK,
    ROOT_LBA = 1 + FAT_BLOCKS, HEADER = ROOT_LBA + ROOT_BLOCKS,
    DISK_BLOCKS = HEADER + FILE_COUNT * BLOCKS + EXTRA_CLUSTERS * SPC
};
typedef struct {
    uint8_t header[HEADER * BLOCK], image[PAK_SIZE], seen[PAK_SIZE / 8];
    unsigned target, data, covered;
    bool writable, failed, committed, ejected;
#ifdef CPAK_V02
    const uint8_t *snapshot;
#endif
} Volume;

#ifdef CPAK_V02
bool mount_maintenance(Volume *v, unsigned selected, const uint8_t id[8], const uint8_t *flash);
bool msc_read_active(void);
bool restore_reset_due(uint32_t now);
#endif

// Backend offsets are relative to the beginning of flash.
const uint8_t *flash_at(uint32_t offset);
bool store_bank(unsigned bank, const uint8_t *image);
bool mount_volume(Volume *v, bool writable, unsigned target);
void volume_reconfigured(Volume *v);
unsigned capacity(const Volume *v);
bool disk_read(const Volume *v, uint32_t lba, uint32_t offset, void *out, uint32_t n);
bool disk_write(Volume *v, uint32_t lba, uint32_t offset, const uint8_t *in, uint32_t n);
