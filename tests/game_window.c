#include "game_window.h"
#include <assert.h>
#include <limits.h>
#include <stdio.h>

enum { FIRST_PAGE_0 = 7, FIRST_PAGE_1 = 1,
       PAGES = UNIT_BYTES / PAGE_BYTES, FOLDER = 2,
       EXPANDED_FIRST = FOLDER * FOLDER_UNITS, P09 = EXPANDED_FIRST + COMPAT_PACK };

static GameWindow game;
static uint8_t flash[LAYOUT_FLASH_BYTES], buffers[2][2 * UNIT_BYTES];
static unsigned saves, selection_writes;
static uint32_t save_offset, save_size, now;

static const uint8_t *read_config(uint32_t offset) {
    assert(offset >= LAYOUT_BASE && offset <= SELECTION_BASE && !(offset % LAYOUT_SECTOR));
    return flash + offset;
}

static bool write_config(uint32_t offset, const uint8_t *page) {
    read_config(offset);
    if (offset == SELECTION_BASE) ++selection_writes;
    memset(flash + offset, 255, LAYOUT_SECTOR);
    memcpy(flash + offset, page, CONFIG_PAGE);
    return true;
}

static bool load(uint32_t offset, uint8_t *image, uint32_t size) {
    assert(offset >= UNIT_BASE && size <= sizeof buffers[0] && offset <= sizeof flash - size);
    memcpy(image, flash + offset, size);
    return true;
}

static bool store(uint32_t offset, const uint8_t *image, uint32_t size) {
    assert(offset >= UNIT_BASE && size <= sizeof buffers[0] && offset <= sizeof flash - size);
    memcpy(flash + offset, image, size);
    save_offset = offset;
    save_size = size;
    ++saves;
    return true;
}

static const NavigationIO io = {{read_config, write_config}, load, store};

static void boot(void) {
    assert(game_window_start(&game, io, buffers[0], buffers[1], sizeof buffers[0], now));
    assert(game.internal_bank == 0);
}

static void prepare(unsigned folder, uint8_t mask, unsigned first) {
    Configuration config = {{{255,255,255,255,255}, 2}, 1};
    config.layout.starts[folder] = mask;
    memset(flash + LAYOUT_BASE, 255, UNIT_BASE - LAYOUT_BASE);
    assert(config_provision(io.config, &config) && selection_save(io.config, &config, first));
    for (unsigned i = 0; i < TOTAL_UNITS; ++i)
        memset(flash + UNIT_BASE + i * UNIT_BYTES, i, UNIT_BYTES);
    now = 0;
    boot();
    saves = selection_writes = 0;
}

static bool select_bank(unsigned bank) {
    uint8_t command[GAME_BLOCK_BYTES];
    memset(command, bank, sizeof command);
    return game_window_write(&game, GAME_SELECT_BLOCK, command, now);
}

static void write_page(unsigned page, const uint8_t *data) {
    for (unsigned offset = 0; offset < PAGE_BYTES; offset += GAME_BLOCK_BYTES)
        assert(game_window_write(&game, (page * PAGE_BYTES + offset) / GAME_BLOCK_BYTES,
                                 data + offset, now));
}

static unsigned word(const uint8_t *p) { return (unsigned)p[0] * 256 + p[1]; }

static void put(uint8_t *p, unsigned value) {
    p[0] = value >> 8;
    p[1] = value;
}

static void checksum(uint8_t *table, unsigned first) {
    unsigned sum = 0;
    for (unsigned i = first * 2; i < PAGE_BYTES; ++i) sum += table[i];
    table[1] = sum;
}

static void format_empty(unsigned banks) {
    uint8_t page[PAGE_BYTES] = {0}, id[32] = {0};
    unsigned first_page = 3 + 2 * banks;
    id[25] = 1;
    id[26] = banks;
    unsigned sum = 0;
    for (unsigned i = 0; i < 28; i += 2) sum += word(id + i);
    put(id + 28, sum);
    put(id + 30, 0xfff2u - sum);
    const unsigned copies[] = {32,96,128,192};
    for (unsigned i = 0; i < sizeof copies / sizeof *copies; ++i)
        memcpy(page + copies[i], id, sizeof id);
    write_page(0, page);
    memset(page, 0, sizeof page);
    write_page(first_page - 2, page);
    write_page(first_page - 1, page);
    for (unsigned bank = 0; bank < banks; ++bank) {
        unsigned first = bank ? FIRST_PAGE_1 : first_page;
        memset(page, 0, sizeof page);
        for (unsigned p = first; p < PAGES; ++p) put(page + 2 * p, 3);
        checksum(page, first);
        write_page(1 + bank, page);
        write_page(1 + banks + bank, page);
    }
}

static void spanning_note(void) {
    uint8_t page[PAGE_BYTES], entry[GAME_BLOCK_BYTES] = "PH6N01";
    assert(select_bank(0));
    format_empty(2);
    memset(page, 0x3a, sizeof page);
    write_page(PAGES - 1, page);
    assert(select_bank(1));
    memset(page, 0xc5, sizeof page);
    write_page(1, page);
    assert(select_bank(0));
    entry[7] = PAGES - 1;
    entry[8] = 2;
    entry[16] = 29;
    assert(game_window_write(&game, 5 * PAGE_BYTES / GAME_BLOCK_BYTES, entry, now));
    for (unsigned bank = 0; bank < 2; ++bank) {
        unsigned first = bank ? FIRST_PAGE_1 : FIRST_PAGE_0;
        memset(page, 0, sizeof page);
        for (unsigned p = first; p < PAGES; ++p) put(page + 2 * p, 3);
        put(page + (bank ? 2 : 2 * (PAGES - 1)), bank ? 1 : 0x101);
        checksum(page, first);
        write_page(1 + bank, page);
        write_page(3 + bank, page);
    }
}

static void validate_note(void) {
    uint8_t block[GAME_BLOCK_BYTES];
    assert(game_window_read(&game, 1, block) && block[26] == 2);
    assert(game_window_read(&game, 5 * PAGE_BYTES / GAME_BLOCK_BYTES, block));
    assert(!memcmp(block, "PH6N01", 6) && word(block + 6) == 0x007f);
    assert(game_window_read(&game, (2 * PAGE_BYTES - GAME_BLOCK_BYTES) / GAME_BLOCK_BYTES, block));
    assert(word(block + GAME_BLOCK_BYTES - 2) == 0x101);
    assert(game_window_read(&game, 2 * PAGE_BYTES / GAME_BLOCK_BYTES, block));
    assert(word(block + 2) == 1);
    assert(game_window_read(&game, GAME_SELECT_BLOCK - 1, block) && block[0] == 0x3a);
    assert(select_bank(1));
    assert(game_window_read(&game, PAGE_BYTES / GAME_BLOCK_BYTES, block) && block[0] == 0xc5);
}

static Action advance(unsigned elapsed) {
    now += elapsed;
    return game_window_poll(&game, false, now);
}

static void save_and_switch(void) {
    prepare(FOLDER, 0xfd, P09);
    format_empty(1);
    assert(advance(QUIET_MS) == NONE && saves == 1);
    uint8_t p09[UNIT_BYTES];
    memcpy(p09, flash + UNIT_BASE + P09 * UNIT_BYTES, sizeof p09);
    assert(nav_request(&game.navigation, NEXT) && advance(1) == NEXT);
    assert(game.navigation.choice.bank == EXPANDED_FIRST && game.internal_bank == 0);
    assert(advance(SETTLE_MS) == NONE && selection_writes == 1);
    assert(select_bank(1) && game.internal_bank == 1 && !game.navigation.dirty);
    assert(advance(QUIET_MS) == NONE && saves == 1 && selection_writes == 1);
    spanning_note();
    validate_note();
    uint8_t block[GAME_BLOCK_BYTES] = {0};
    assert(!select_bank(2) && !select_bank(255) && game.internal_bank == 1);
    block[GAME_BLOCK_BYTES - 1] = 1;
    assert(!game_window_write(&game, GAME_SELECT_BLOCK, block, now));
    assert(!game_window_write(&game, UINT_MAX, block, now));
    assert(!game_window_read(&game, GAME_SELECT_BLOCK, block) && !game_window_read(&game, UINT_MAX, block));
    assert(game.navigation.choice.bank == EXPANDED_FIRST && selection_writes == 1);

    for (unsigned i = 0; i < 4; ++i) {
        assert(game_window_poll(&game, true, now += 50) == NONE);
        assert(game_window_poll(&game, true, now += 25) == NONE);
        assert(advance(50) == NONE && advance(25) == NONE);
    }
    assert(advance(350) == NONE && game.navigation.pending == 1);
    uint32_t remaining = QUIET_MS - (now - game.navigation.last_write);
    assert(advance(remaining - 1) == NONE && saves == 1 && game.internal_bank == 1);
    assert(advance(1) == NONE && saves == 2 && game.internal_bank == 1);
    assert(save_offset == UNIT_BASE + EXPANDED_FIRST * UNIT_BYTES && save_size == 2 * UNIT_BYTES);
    assert(advance(1) == COMPAT && game.navigation.choice.bank == P09 && game.internal_bank == 0);
    assert(!select_bank(1));
    assert(!memcmp(game.navigation.active, p09, sizeof p09));
    assert(!memcmp(flash + UNIT_BASE + P09 * UNIT_BYTES, p09, sizeof p09));
    for (unsigned i = 0; i < TOTAL_UNITS; ++i)
        if (i != EXPANDED_FIRST && i != EXPANDED_FIRST + 1 && i != P09)
            for (unsigned j = 0; j < UNIT_BYTES; ++j)
                assert(flash[UNIT_BASE + i * UNIT_BYTES + j] == i);
    assert(nav_request(&game.navigation, NEXT) && advance(1) == NEXT);
    assert(advance(SETTLE_MS) == NONE);
    boot();
    assert(game.navigation.choice.bank == EXPANDED_FIRST);
    validate_note();
}

static void folder_boundaries(void) {
    for (unsigned folder = 0; folder < LAYOUT_FOLDERS; ++folder) {
        unsigned first = folder * FOLDER_UNITS + CONFIG_UNITS - 2;
        prepare(folder, 0x7f, first);
        uint8_t block[GAME_BLOCK_BYTES];
        assert(game_window_read(&game, GAME_SELECT_BLOCK - 1, block) && block[0] == first);
        assert(select_bank(1));
        assert(game_window_read(&game, GAME_SELECT_BLOCK - 1, block) && block[0] == first + 1);
        assert(!select_bank(2) && game.internal_bank == 1);
        assert(nav_request(&game.navigation, FORWARD) && advance(1) == FORWARD);
        assert(game.internal_bank == 0 && game.navigation.choice.bank ==
               (folder + 1) % LAYOUT_FOLDERS * FOLDER_UNITS);
        assert(!select_bank(1) && saves == 0);
    }
}

int main(int argc, char **argv) {
    assert(argc <= 2);
    save_and_switch();
    if (argc == 2) {
        FILE *out = fopen(argv[1], "wb");
        assert(out && fwrite(flash + UNIT_BASE + EXPANDED_FIRST * UNIT_BYTES,
                             1, 2 * UNIT_BYTES, out) == 2 * UNIT_BYTES);
        assert(!fclose(out));
    }
    folder_boundaries();
    puts("PASS 64 KiB game windows, spanning save, separate Pak selection and P09 isolation");
}
