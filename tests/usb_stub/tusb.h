// Minimal TinyUSB surface for the native MSC callback regression.
#pragma once
#include <stdint.h>
enum {
    SCSI_SENSE_NOT_READY = 2, SCSI_SENSE_ILLEGAL_REQUEST = 5,
    SCSI_SENSE_DATA_PROTECT = 7, SCSI_CMD_PREVENT_ALLOW_MEDIUM_REMOVAL = 0x1e
};
void tud_msc_set_sense(uint8_t lun, uint8_t key, uint8_t asc, uint8_t ascq);

typedef enum { HID_REPORT_TYPE_FEATURE=3 } hid_report_type_t;
uint16_t tud_hid_get_report_cb(uint8_t,uint8_t,hid_report_type_t,uint8_t *,uint16_t);
void tud_hid_set_report_cb(uint8_t,uint8_t,hid_report_type_t,const uint8_t *,uint16_t);
