#include "layout.h"
#include <assert.h>
#include <limits.h>
#include <stdio.h>
#include <string.h>

// Independent oracle: compose eight units from allowed sizes, then encode
// those compositions. Do not decode masks with the mapper to derive answers.
typedef struct { unsigned count, sizes[8]; } Expected;
static Expected cases[256];

static void compose(unsigned limit, unsigned used, unsigned mask, Expected e) {
    if (used == 8) {
        assert(!cases[mask].count);
        cases[mask] = e;
        return;
    }
    for (unsigned size = 1; size <= limit && used + size <= 8; ++size) {
        e.sizes[e.count++] = size;
        compose(limit, used + size, mask | (1u << used), e);
        --e.count;
    }
}

static void check_pack(const Layout *l, unsigned f, unsigned p, unsigned first,
                       unsigned span, unsigned *ownership) {
    PackSpan pack;
    uint32_t addr;
    unsigned bytes = span * 32768, base = 0x98000 + first * 32768;
    assert(layout_pack(l,f,p,&pack));
    assert(pack.folder == f && pack.pack == p && pack.first == first && pack.span == span);
    assert(layout_range(l,first,0,bytes,&addr) && addr == base);
    assert(layout_range(l,first,bytes-1,1,&addr) && addr == base + bytes - 1);
    assert(!layout_range(l,first,bytes-1,2,&addr));
    assert(!layout_range(l,first,bytes,1,&addr));
    assert(!layout_range(l,first,0,0,&addr));
    assert(!layout_range(l,first,1,UINT32_MAX,&addr));
    assert(!layout_range(l,first,UINT32_MAX,2,&addr));
    assert(!layout_window(l,first,span,0,1,&addr));
    assert(!layout_window(l,first,UINT_MAX,0,1,&addr));
    for (unsigned b = 0; b < span; ++b) {
        unsigned unit = first + b, offset = 0x98000 + unit * 32768;
        assert(unit / 9 == f && offset % 4096 == 0);
        assert(!(*ownership & (1u << (unit % 9))));
        *ownership |= 1u << (unit % 9);
        assert(layout_owner(l,unit,&pack));
        assert(pack.folder == f && pack.pack == p && pack.first == first && pack.span == span);
        assert(layout_selection(l,unit,&pack) == (b == 0));
        if (b) {
            assert(!layout_range(l,unit,0,1,&addr));
            assert(!layout_window(l,unit,0,0,1,&addr));
            assert(layout_range(l,first,b*32768-1,2,&addr) && addr == offset-1);
        }
        assert(layout_window(l,first,b,0,32768,&addr) && addr == offset);
        assert(layout_window(l,first,b,32767,1,&addr) && addr == offset+32767);
        assert(!layout_window(l,first,b,32767,2,&addr));
        assert(!layout_window(l,first,b,32768,1,&addr));
        assert(!layout_window(l,first,b,UINT32_MAX,1,&addr));
        assert(!layout_window(l,first,b,1,UINT32_MAX,&addr));
        assert(!layout_window(l,first,b,0,0,&addr));
    }
}

int main(int argc, char **argv) {
    if (argc == 2 && !strcmp(argv[1], "--reserved-offset")) {
        printf("%u\n", (unsigned)LAYOUT_BASE);
        return 0;
    }
    assert(LAYOUT_BASE == 0x95000 && SELECTION_BASE == 0x97000 && UNIT_BASE == 0x98000);
    assert(UNIT_BASE + TOTAL_UNITS * UNIT_BYTES == 0x200000);
    const unsigned counts[] = {0, 1, 34, 81, 108};
    PackSpan pack;
    uint32_t addr = 0;
    Layout l = {{255,255,255,255,255}, 1};
    assert(!layout_valid(NULL) && !layout_pack(&l,0,0,NULL));
    assert(!layout_pack(&l,5,0,&pack) && !layout_pack(&l,0,9,&pack));
    assert(!layout_pack(&l,UINT_MAX,UINT_MAX,&pack));
    assert(!layout_owner(&l,45,&pack) && !layout_selection(&l,UINT_MAX,&pack));
    assert(!layout_range(&l,45,0,1,&addr) && !layout_window(&l,UINT_MAX,0,0,1,&addr));
    assert(!layout_range(&l,0,0,1,NULL) && !layout_window(&l,0,0,0,1,NULL));
    l.max_span = 0;
    assert(!layout_valid(&l));
    l.max_span = 5;
    assert(!layout_valid(&l));
    for (unsigned limit = 1; limit <= 4; ++limit) {
        l.max_span = limit;
        memset(cases,0,sizeof cases);
        compose(limit,0,0,(Expected){0});
        for (unsigned f = 0; f < 5; ++f) {
            unsigned valid = 0;
            for (unsigned mask = 0; mask < 256; ++mask) {
                l.starts[f] = mask;
                Expected e = cases[mask];
                assert(layout_valid(&l) == (e.count != 0));
                if (!e.count) {
                    assert(!layout_pack(&l,f,8,&pack));
                    assert(!layout_range(&l,((f+1)%5)*9,0,1,&addr));
                    continue;
                }
                ++valid;
                unsigned first = f*9, owned = 0;
                for (unsigned p = 0; p < e.count; ++p) {
                    check_pack(&l,f,p,first,e.sizes[p],&owned);
                    first += e.sizes[p];
                }
                for (unsigned p = e.count; p < 8; ++p) assert(!layout_pack(&l,f,p,&pack));
                check_pack(&l,f,8,f*9+8,1,&owned);
                assert(owned == 0x1ff);
            }
            assert(valid == counts[limit]);
        }
    }
    l = (Layout){{0xff,0x55,0x49,0x11,0x91},4};
    assert(layout_pack(&l,2,1,&pack) && pack.first == 21 && pack.span == 3);
    assert(layout_window(&l,21,1,0,1,&addr) && addr == 0x148000);
    assert(layout_window(&l,44,0,32767,1,&addr) && addr == 0x1fffff);
    puts("PASS v0.2: 45 units, 5 x 256 masks x 4 limits, 1/34/81/108 layouts, P09 and ranges");
}
