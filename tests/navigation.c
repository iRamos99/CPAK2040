#include "navigation.h"
#include <assert.h>
#include <stdio.h>

static Navigation nav;
static uint8_t flash[LAYOUT_FLASH_BYTES], buffers[2][MODEL_MAX_SPAN * UNIT_BYTES];
static unsigned loads, saves, meta, cut, fail_sector;
static bool race_load, race_save, bad_load, bad_save, corrupt;
static uint32_t tick;
static const Configuration standard = {{{255,255,255,255,255},1},1};
static const Configuration mixed = {{{255,255,0x49,0x55,0x11},4},2};

static const uint8_t *page(uint32_t address) {
    assert(address >= LAYOUT_BASE && address < UNIT_BASE && !(address % LAYOUT_SECTOR));
    return flash + address;
}

static bool replace(uint32_t address, const uint8_t *data) {
    (void)page(address);
    ++meta;
    memset(flash + address, 0xff, LAYOUT_SECTOR);
    unsigned size = address == fail_sector ? cut : CONFIG_PAGE;
    memcpy(flash + address, data, size);
    if (corrupt) flash[address] ^= 1;
    return size == CONFIG_PAGE;
}

static bool load(uint32_t address, uint8_t *dst, uint32_t size) {
    assert(address >= UNIT_BASE && address <= sizeof flash - size);
    ++loads;
    memcpy(dst, flash + address, size);
    if (race_load) {
        race_load = false;
        assert(nav_write(&nav,0,7,99,tick));
    }
    return !bad_load;
}

static bool store(uint32_t address, const uint8_t *snapshot, uint32_t size) {
    assert(nav.busy && nav_light(&nav,tick) && !nav_poll(&nav,false,tick));
    assert(address == UNIT_BASE + nav.choice.bank * UNIT_BYTES);
    assert(address <= sizeof flash - size && size <= sizeof buffers[0]);
    ++saves;
    if (race_save) {
        race_save = false;
        uint8_t old = snapshot[7];
        assert(nav_write(&nav,0,7,88,tick));
        assert(snapshot[7] == old);
    }
    if (bad_save) return false;
    memcpy(flash + address,snapshot,size);
    return !memcmp(flash + address,snapshot,size);
}

static const NavigationIO io = {{page,replace},load,store};

static bool boot(unsigned limit) {
    return nav_start(&nav,io,limit,buffers[0],buffers[1],sizeof buffers[0],tick);
}

static void fresh(const Configuration *c, unsigned first) {
    memset(flash + LAYOUT_BASE,0xff,UNIT_BASE - LAYOUT_BASE);
    assert(config_provision(io.config,c));
    assert(selection_save(io.config,c,first));
    tick = UINT32_MAX - 250;
    assert(boot(c->layout.max_span) && nav.status == MIRRORED && nav.choice.bank == first);
    meta = saves = loads = 0;
}

static Action poll(bool raw, unsigned delta) {
    tick += delta;
    return nav_poll(&nav,raw,tick);
}

// Both edges bounce. A following press starts just before the deadline and
// remains down past it. No earlier action may be acknowledged.
static Action gesture(const char *sequence) {
    unsigned gap = 0;
    for (; *sequence; ++sequence) {
        bool held = *sequence == 'l';
        assert(!poll(true,gap ? gap-1 : 1));
        assert(!poll(false,2) && !poll(true,2));
        assert(!poll(true,24) && !poll(true,1));
        assert(!poll(false,(held ? 1500 : 1499)-29));
        assert(!poll(true,2) && !poll(false,2));
        assert(!poll(false,24) && !poll(false,1));
        gap = held ? 1000 : 350;
    }
    assert(!poll(false,gap-1));
    return poll(false,1);
}

static void navigation(void) {
    fresh(&standard,16); // F02/P08
    assert(gesture("s") == NEXT && nav.choice.bank == 17);
    assert(gesture("s") == NEXT && nav.choice.bank == 9);
    fresh(&mixed,24); // F03/P03 starts at unit seven
    assert(nav.led.pulses == 3 && nav.led.tail == 3);
    assert(gesture("s") == NEXT && nav.choice.bank == 26);
    for (unsigned t=0; t<2400; ++t)
        assert(nav_light(&nav,tick+t) == (t<2160 && t%240<120));
    fresh(&mixed,44);
    assert(gesture("ss") == FORWARD && nav.choice.bank == 0);
    assert(nav.led.pulses == 1 && nav.led.half == SLOW);
    fresh(&mixed,8);
    assert(gesture("sss") == BACK && nav.choice.bank == 36);
    assert(nav.led.pulses == 5 && nav.led.half == SLOW);
    fresh(&mixed,29); // F04/P02
    assert(gesture("ssss") == COMPAT && nav.choice.bank == 35 && loads == 1);
    assert(nav.led.pulses == 9 && nav.led.half == FAST);
    assert(!poll(false,1999) && !meta);
    assert(!poll(false,1) && meta == 1);
    assert(gesture("ssss") == COMPAT && loads == 1 && meta == 1);
    assert(boot(4) && nav.choice.bank == 35 && nav.led.tail == 9);
    assert(nav_request(&nav,NEXT) && poll(false,1) == NEXT);
    assert(nav.choice.bank == 27 && nav.led.pulses == 1 && nav.led.half == FAST);
    assert(nav_request(&nav,BACK) && poll(false,1) == BACK);
    assert(nav.led.pulses == 3 && nav.led.half == SLOW);
    assert(!poll(false,2000) && boot(4) && nav.choice.bank == 18);

    const char *invalid[] = {"sssss","ssssssssss","sl","ls","ssssl","llll","lllll","llls","lls"};
    for (unsigned i=0; i<sizeof invalid/sizeof *invalid; ++i) {
        fresh(&standard,1);
        assert(!gesture(invalid[i]) && !poll(false,1000));
        assert(nav.choice.bank == 1 && !nav.pending && !nav.usb && !loads && !meta);
    }
    fresh(&mixed,21);
    assert(gesture("l") == BACKUP && nav.usb == BACKUP && nav.choice.bank == 21);
    assert(!nav_write(&nav,0,0,1,tick) && !nav_request(&nav,COMPAT));
    fresh(&mixed,21);
    assert(gesture("ll") == RESTORE && nav.usb == RESTORE && nav.choice.bank == 21);
    fresh(&standard,44);
    assert(gesture("lll") == MAINTENANCE && nav.usb == MAINTENANCE);
    assert(nav.choice.bank == 44 && !meta && !saves && !loads);
    assert(!nav_request(&nav,NEXT));
    fresh(&standard,0);
    assert(nav_request(&nav,COMPAT) && nav_request(&nav,RESTORE));
    assert(poll(false,1) == COMPAT && !poll(false,1999) && !nav.usb);
    assert(!poll(false,1) && meta == 1 && poll(false,1) == RESTORE);
    assert(nav.choice.bank == 8 && nav.usb == RESTORE);
}

static void boundaries(void) {
    // Raw edge exactly at expiry begins a separate gesture, even at wrap.
    for (unsigned duration = 1499; duration <= 1500; ++duration) {
        Button b = {0};
        uint32_t start = 0u - duration - 25u;
        assert(!sample_configurable(&b,true,start));
        assert(!sample_configurable(&b,true,start+25));
        assert(!sample_configurable(&b,false,start+duration));
        assert(!sample_configurable(&b,false,0));
        unsigned gap = duration == 1500 ? 1000 : 350;
        assert(!sample_configurable(&b,false,gap-1));
        assert(sample_configurable(&b,true,gap) == (duration == 1500 ? BACKUP : NEXT));
        assert(!sample_configurable(&b,true,gap+25) && b.down);
    }
    fresh(&standard,0);
    assert(nav_request(&nav,COMPAT) && poll(false,1) == COMPAT);
    assert(!poll(false,1999) && !meta);
    assert(!poll(false,1) && meta == 1 && boot(1) && nav.choice.bank == 8);
    assert(!poll(false,6000) && !nav_light(&nav,tick));
    assert(!poll(false,0u-6000u) && !nav_light(&nav,tick));
}

static void cycles(void) {
    unsigned valid = 0;
    for (unsigned mask=0; mask<=255; ++mask) {
        Configuration c = standard;
        c.layout.max_span = 4;
        memset(c.layout.starts,mask,sizeof c.layout.starts);
        if (!layout_valid(&c.layout)) continue;
        ++valid;
        for (unsigned f=0; f<5; ++f) {
            unsigned base = f*9, logical = 1;
            fresh(&c,base);
            for (unsigned unit=1; unit<=8; ++unit) {
                if (unit != 8 && !(mask & (1u << unit))) continue;
                assert(nav_request(&nav,NEXT) && poll(false,1) == NEXT);
                assert(nav.choice.bank == base+unit);
                assert(nav.led.pulses == (unit == 8 ? 9 : ++logical));
            }
            assert(nav_request(&nav,NEXT) && poll(false,1) == NEXT);
            assert(nav.choice.bank == base && !poll(false,2000) && !meta);
        }
    }
    assert(valid == 108);
}

static void persistence(void) {
    memset(flash+LAYOUT_BASE,0xff,UNIT_BASE-LAYOUT_BASE);
    assert(!boot(1) && !meta && !loads);
    Configuration invalid = standard;
    invalid.layout.starts[2] = 0;
    assert(!config_provision(io.config,&invalid) && !meta);
    invalid = standard;
    invalid.generation = 0;
    assert(!config_provision(io.config,&invalid) && !meta);
    // Simulate losing power at every byte of either page program.
    for (unsigned copy=0; copy<2; ++copy) {
        fail_sector = LAYOUT_BASE + copy*LAYOUT_SECTOR;
        for (cut=0; cut<CONFIG_PAGE; ++cut) {
            memset(flash+LAYOUT_BASE,0xff,UNIT_BASE-LAYOUT_BASE);
            assert(!config_provision(io.config,&mixed));
            assert(boot(4) == (copy == 1));
            assert(nav.status == (copy ? DEGRADED : RECOVERY));
            if (!copy) {
                assert(!nav_write(&nav,0,0,7,0) && !nav_request(&nav,RESTORE));
                assert(!nav_poll(&nav,true,0) && !nav_poll(&nav,false,5000));
            }
            unsigned saved = fail_sector;
            fail_sector = 0;
            assert(config_provision(io.config,&mixed) && boot(4) && nav.status == MIRRORED);
            fail_sector = saved;
        }
    }
    fail_sector = 0;
    fresh(&mixed,21);
    assert(!boot(3)); // valid record, unsupported firmware capacity
    assert(!selection_save(io.config,&mixed,22) && !meta);
    assert(!nav_start(&nav,io,4,buffers[0],buffers[0],sizeof buffers[0],tick));
    assert(!nav_start(&nav,io,4,buffers[0],buffers[1],UNIT_BYTES,tick));
    assert(config_provision(io.config,&mixed) && !meta);
    for (unsigned i=0; i<2; ++i) {
        flash[LAYOUT_BASE+i*LAYOUT_SECTOR+127] ^= 1;
        assert(boot(4) && nav.status == DEGRADED && nav.choice.bank == 21);
        assert(config_provision(io.config,&mixed) && meta == i+1);
        assert(boot(4) && nav.status == MIRRORED && nav.choice.bank == 21);
    }
    fail_sector = SELECTION_BASE;
    cut = 100;
    assert(!selection_save(io.config,&mixed,26) && boot(4) && nav.choice.bank == 0);
    fail_sector = 0;
    fresh(&mixed,21);
    flash[SELECTION_BASE+13] ^= 1;
    assert(boot(4) && nav.choice.bank == 0 && !meta);
    assert(selection_save(io.config,&mixed,21));
    uint8_t old[CONFIG_PAGE];
    memcpy(old,flash+LAYOUT_BASE,sizeof old);
    Configuration newer = mixed;
    ++newer.generation;
    assert(!config_provision(io.config,&newer));
    memset(flash+LAYOUT_BASE,0xff,2*LAYOUT_SECTOR);
    assert(config_provision(io.config,&newer));
    assert(boot(4) && nav.choice.bank == 0); // stale selection
    assert(!selection_save(io.config,&mixed,0));
    memcpy(flash+LAYOUT_BASE,old,sizeof old);
    assert(!boot(4)); // valid but disagreeing generations
    flash[LAYOUT_BASE] ^= 1;
    assert(boot(4) && nav.status == DEGRADED);
    flash[LAYOUT_BASE+LAYOUT_SECTOR] ^= 1;
    assert(!boot(4) && !nav_request(&nav,NEXT));
    assert(!config_provision(io.config,&newer));
    fresh(&standard,0);
    corrupt = true;
    assert(gesture("s") == NEXT && !poll(false,2000) && nav.fault);
    corrupt = false;
    assert(boot(1) && nav.choice.bank == 0);
    fresh(&mixed,21);
    assert(nav_write(&nav,0,0,54,tick));
    memset(flash+LAYOUT_BASE,0xff,2*LAYOUT_SECTOR);
    assert(config_provision(io.config,&newer));
    assert(!poll(false,5000) && !saves && nav.status == RECOVERY);
}

static void deferred(void) {
    fresh(&standard,11); // F02/P03
    assert(nav_write(&nav,0,7,11,tick));
    // Deliver four actual short clicks during the quiet period.
    for (int i=0;i<4;++i) {
        assert(!poll(true,20) && !poll(true,25) && !poll(false,40) && !poll(false,25));
    }
    assert(!poll(false,350) && nav.pending == 1 && nav_light(&nav,tick));
    assert(nav_write(&nav,0,7,22,tick) && !poll(false,4999) && !saves);
    race_save = true;
    assert(!poll(false,1) && nav.dirty && nav.choice.bank == 11);
    assert(flash[UNIT_BASE+11*UNIT_BYTES+7] == 22);
    bad_save = true;
    assert(!poll(false,5000) && nav.dirty && !loads);
    bad_save = false;
    assert(!poll(false,5000) && !nav.dirty);
    assert(flash[UNIT_BASE+11*UNIT_BYTES+7] == 88);
    race_load = true;
    assert(!poll(false,1) && nav.dirty && nav.choice.bank == 11);
    assert(!poll(false,5000) && poll(false,1) == COMPAT);
    assert(nav.choice.bank == 17 && nav.active[7] == 17);
    assert(flash[UNIT_BASE+11*UNIT_BYTES+7] == 99 && nav.led.pulses == 9);

    fresh(&mixed,21);
    assert(!nav_write(&nav,3,0,1,tick) && !nav_write(&nav,0,UNIT_BYTES,1,tick));
    assert(nav_write(&nav,2,UNIT_BYTES-1,42,tick));
    assert(nav_request(&nav,NEXT) && nav_request(&nav,COMPAT));
    assert(!poll(false,5000) && flash[UNIT_BASE+24*UNIT_BYTES-1] == 42);
    assert(flash[UNIT_BASE+24*UNIT_BYTES] == 24);
    assert(poll(false,1) == NEXT && nav.choice.bank == 24);
    assert(poll(false,1) == COMPAT && nav.choice.bank == 26);
    fresh(&standard,3);
    assert(nav_write(&nav,0,0,77,tick));
    for (int i=0;i<8;++i) assert(nav_request(&nav,NEXT));
    assert(!nav_request(&nav,RESTORE) && nav.overflow && !nav.pending);
    assert(!poll(false,5000) && saves == 1 && nav.choice.bank == 3 && !nav.usb);
    fresh(&standard,0);
    bad_load = true;
    assert(nav_request(&nav,NEXT) && !poll(false,1) && nav.fault && !nav.choice.bank);
    bad_load = false;
}

int main(void) {
    for (unsigned i=0; i<TOTAL_UNITS; ++i)
        memset(flash+UNIT_BASE+i*UNIT_BYTES,i,UNIT_BYTES);
    persistence();
    navigation();
    boundaries();
    cycles();
    deferred();
    puts("PASS v0.2 navigation, P09, USB, deferred saves, recovery and 512 interrupted programs");
}
