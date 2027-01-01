// PIO0 holds /CE and /WE high throughout local calibration. PIO1
// side-sets only /OE as a timing marker and drives GP15..22 locally.
static bool local_reference(unsigned v,bool delayed) {
    const unsigned hi=pio_encode_sideset(1,1);
    uint16_t ops[]={
        pio_encode_pull(false,true)|hi,
        pio_encode_out(pio_pins,8)|hi,
        pio_encode_out(pio_pindirs,8)|hi|pio_encode_delay(15),
        pio_encode_set(pio_x,29)|pio_encode_delay(2),
        pio_encode_jmp_x_dec(4)|pio_encode_delay(3), // 3+30*4 ticks low
        pio_encode_nop()|hi|pio_encode_delay(15),
        pio_encode_nop()|hi|pio_encode_delay(15),
        pio_encode_out(pio_pindirs,8)|hi, // zero from third byte
        pio_encode_jmp(8)|hi
    };
    if(!delayed) ops[5]=ops[7];
    pio_sm_set_enabled(pio1,0,false);
    for(unsigned i=0;i<sizeof ops/sizeof ops[0];i++) pio1->instr_mem[i]=ops[i];
    pio_sm_config c=pio_get_default_sm_config();
    sm_config_set_sideset(&c,1,false,false);
    sm_config_set_sideset_pins(&c,27);
    sm_config_set_out_pins(&c,15,8);
    sm_config_set_out_shift(&c,true,false,32);
    pio_sm_init(pio1,0,0,&c);
    pio_sm_set_pindirs_with_mask(pio1,0,PROBE_OE,CONTROL|DATA_BITS);
    pio_sm_exec(pio1,0,pio_encode_nop()|hi);
    for(unsigned i=15;i<=22;i++) pio_gpio_init(pio1,i);
    pio_gpio_init(pio1,27);
    busy_wait_us_32(5);
    bool ok=(gpio_get_all()&(CONTROL|DATA_BITS))==(CONTROL|((v^255u)<<15));
    if(ok) {
        arm_capture();
        pio_sm_put(pio1,0,0xff00|v);
        pio_sm_set_enabled(pio1,0,true);
        ok=finish_capture() && pio_sm_get_pc(pio1,0)==8;
    }
    pio_sm_set_enabled(pio1,0,false);
    for(unsigned i=15;i<=22;i++) gpio_set_function(i,GPIO_FUNC_SIO);
    gpio_set_function(27,GPIO_FUNC_PIO0);
    return ok;
}

static bool calibrate(void) {
    for(unsigned trial=0;trial<32;trial++) for(unsigned v=0;v<=255;v+=255) {
        if(!stdio_usb_connected()) return false;
        bias(!v);
        if(cycle(WRITE_CYCLE,0,v,500)!=v) return false;
        unsigned times[3][8];
        for(unsigned mode=0;mode<3;mode++) {
            busy_wait_us_32(30);
            if((gpio_get_all()&(CONTROL|DATA_BITS))!=(CONTROL|((v^255u)<<15))) return false;
            if(mode==2) {
                arm_capture();
                unsigned got=cycle(READ_CYCLE,0,0,123);
                if(!finish_capture() || got!=v) return false;
            } else if(!local_reference(v,mode==1)) return false;
            if(!delays(samples,v,mode!=2,times[mode])) return false;
        }
        printf("CAL %u %02X",trial,v);
        bool valid=true;
        for(unsigned mode=0;mode<3;mode++) for(unsigned b=0;b<8;b++) {
            printf(" %u",times[mode][b]);
            if(mode==1 && (times[1][b]<times[0][b]+224 || times[1][b]>times[0][b]+288))
                valid=false;
        }
        puts("");
        if(!valid) { puts("FAIL reference offset outside 256 +/- 32 ns"); return false; }
    }
    return true;
}
