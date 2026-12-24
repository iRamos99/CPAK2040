#pragma once
#include <stdint.h>
void flash_range_erase(unsigned at,unsigned n);
void flash_range_program(unsigned at,const uint8_t *data,unsigned n);
