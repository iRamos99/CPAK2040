// Included only in the isolated clone fixture master.
static bool stress(void) {
    for(unsigned p=0;p<32;p++) {
        for(unsigned rw=0;rw<2;rw++) for(unsigned i=0;i<RAM_BYTES;i++) {
            if(!(i&255) && !stdio_usb_connected()) return false;
            unsigned addr=shuffle_addr(i,p);
            unsigned v=stress_byte(addr,p);
            unsigned got=cycle(rw?READ_CYCLE:WRITE_CYCLE,addr,v,123);
            if(!check(p,addr,123,v,got)) return false;
        }
        printf("OK round=%u transfers=65536\n",p+1);
    }
    return true;
}

// Isolate each strobe. Seed the opposite byte before a narrow write.
// Bias against the expected byte and allow passive settling before reads.
static bool widths(void) {
    const unsigned ticks[]={123,96,80,64,56,48,44,40,38,36,34,32,30,28,26,24,22,20,18,16,14,12,10,8};
    for(unsigned wr=0;wr<2;wr++) {
        unsigned last=0;
        for(unsigned j=0;j<sizeof ticks/sizeof ticks[0];j++) {
            unsigned n=ticks[j], errors=0;
            for(unsigned i=0;i<256;i++) {
                unsigned addr=shuffle_addr(i,j);
                unsigned v=i&1?255:0;
                bias(!v);
                unsigned seed=wr?(v^255):v;
                if(cycle(WRITE_CYCLE,addr,seed,123)!=seed) return false;
                if(wr) {
                    if(cycle(READ_CYCLE,addr,0,123)!=seed ||
                       cycle(WRITE_CYCLE,addr,v,n)!=v) return false;
                }
                busy_wait_us_32(25);
                if(((gpio_get_all()&DATA_BITS)>>15)!=(v^255)) return false;
                unsigned got=cycle(READ_CYCLE,addr,0,wr?123:n);
                if(fault) return false;
                errors+=got!=v;
            }
            printf("WIDTH %s ns=%u errors=%u/256\n",wr?"WE":"OE",8*n,errors);
            if(errors) break;
            last=n;
        }
        if(!last) return false;
        printf("SHORTEST_PASS %s ns=%u\n",wr?"WE":"OE",last*8);
    }
    return true;
}

// PIO1 SM0 owns control and data for one selected read-write-read.
// X checks the entire byte before allowing the master to enable outputs.
// Both reads end with a sample one tick before /OE rises. All pulses
// are 123 ticks. The gate returns a nonzero low byte on a skipped write.
static void configure_pair(unsigned r,unsigned w) {
    uint16_t ops[]={
        pio_encode_pull(false,true), pio_encode_out(pio_pins,8),
        pio_encode_set(pio_pins,6)|pio_encode_delay(31),
        pio_encode_set(pio_pins,4), pio_encode_set(pio_y,29),
        pio_encode_jmp_y_dec(5)|pio_encode_delay(3), pio_encode_in(pio_pins,8),
        pio_encode_set(pio_pins,6), pio_encode_push(false,true),
        pio_encode_set(pio_y,30), pio_encode_jmp_y_dec(10)|pio_encode_delay(r-1),
        pio_encode_in(pio_pins,8), pio_encode_mov(pio_x,pio_isr),
        pio_encode_jmp_not_x(15), pio_encode_jmp(31),
        pio_encode_mov_not(pio_osr,pio_null),
        pio_encode_out(pio_pindirs,8)|pio_encode_delay(31),
        pio_encode_set(pio_pins,2)|pio_encode_delay(1), pio_encode_set(pio_y,29),
        pio_encode_jmp_y_dec(19)|pio_encode_delay(3),
        pio_encode_set(pio_pins,6)|pio_encode_delay(31),
        pio_encode_mov(pio_osr,pio_null), pio_encode_out(pio_pindirs,8),
        pio_encode_set(pio_y,30), pio_encode_jmp_y_dec(24)|pio_encode_delay(w-1),
        pio_encode_set(pio_pins,4), pio_encode_set(pio_y,29),
        pio_encode_jmp_y_dec(27)|pio_encode_delay(3), pio_encode_in(pio_pins,8),
        pio_encode_set(pio_pins,7), pio_encode_in(pio_null,8), pio_encode_push(false,true)
    };
    _Static_assert(sizeof ops==64,"pair uses 32 instructions");
    // This fixture exclusively owns PIO1. Only replace code while stopped.
    pio_sm_set_enabled(pio1,0,false);
    for(unsigned i=0;i<32;i++) pio1->instr_mem[i]=ops[i];
    pio_sm_config c=pio_get_default_sm_config();
    sm_config_set_set_pins(&c,26,3);
    sm_config_set_in_pins(&c,15);
    sm_config_set_in_shift(&c,false,false,32);
    sm_config_set_out_pins(&c,15,8);
    sm_config_set_out_shift(&c,true,false,32);
    pio_sm_init(pio1,0,0,&c);
    pio_sm_exec(pio1,0,pio_encode_set(pio_pins,7));
    pio_sm_set_consecutive_pindirs(pio1,0,26,3,true);
    pio_sm_set_consecutive_pindirs(pio1,0,15,8,false);
    pio_sm_set_enabled(pio1,0,true);
}

static bool turnaround(void) {
    bias(false);
    // First vary write-to-read at a conservative release gate, then
    // shorten the gate with a fixed write-to-read interval.
    for(unsigned axis=0;axis<2;axis++) for(unsigned d=8;d;d--) {
        unsigned r=axis?d:8,w=axis?8:d;
        configure_pair(r,w);
        for(unsigned i=0;i<256;i++) {
            unsigned v=i&1?0x55:0xaa;
            if(!stdio_usb_connected() || cycle(WRITE_CYCLE,i,255,123)!=255) return false;
            busy_wait_us_32(25);
            if(gpio_get_all()&DATA_BITS) return false;
            for(unsigned pin=15;pin<=22;pin++) pio_gpio_init(pio1,pin);
            for(unsigned pin=26;pin<=28;pin++) pio_gpio_init(pio1,pin);
            pio_sm_put(pio1,0,v);
            uint32_t begin=time_us_32();
            while(pio_sm_get_rx_fifo_level(pio1,0)<2 && time_us_32()-begin<1000) {}
            bool ready=pio_sm_get_rx_fifo_level(pio1,0)==2;
            if(!ready) pio_sm_set_enabled(pio1,0,false);
            for(unsigned pin=26;pin<=28;pin++) gpio_set_function(pin,GPIO_FUNC_PIO0);
            for(unsigned pin=15;pin<=22;pin++) gpio_set_function(pin,GPIO_FUNC_SIO);
            busy_wait_us_32(5);
            if(!ready) return false;
            unsigned a=pio_sm_get(pio1,0),b=pio_sm_get(pio1,0);
            if(a!=255) { printf("FAIL first read %02X\n",a); return false; }
            if(b&255) {
                printf("LIMIT gate_ns=%u remaining=%02X trial=%u write skipped\n",gate_ns(r),b,i);
                return axis && d<8;
            }
            if(!check(i,i,123,v,b>>8)) return false;
        }
        printf("PAIR gate_ns=%u drive_ns=%u WE_rise_to_OE_fall_ns=%u count=256\n",
               gate_ns(r),gate_ns(r)+32,write_gap_ns(w));
    }
    return true;
}
