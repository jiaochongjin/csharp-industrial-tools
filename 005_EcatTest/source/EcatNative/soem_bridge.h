/*
 * soem_bridge.h - C ABI bridge for EcatTest (SOEM 1.4.0 + Npcap/WinPcap)
 *
 * All functions are cdecl and exported from soem_bridge.dll (x64).
 * EtherCAT protocol handling is delegated to SOEM 1.4.0; this layer only
 * exposes a flat, blittable API for the WPF application and taps raw
 * TX/RX frames in the SOEM win32 NIC driver for passive monitoring.
 */
#ifndef ECAT_SOEM_BRIDGE_H
#define ECAT_SOEM_BRIDGE_H

#include <stdint.h>

#ifdef _WIN32
#  ifdef ECAT_BRIDGE_EXPORTS
#    define ECAT_API __declspec(dllexport)
#  else
#    define ECAT_API __declspec(dllimport)
#  endif
#else
#  define ECAT_API
#endif

#ifdef __cplusplus
extern "C" {
#endif

#define ECAT_CAPTURE_MAX_FRAME 1600

typedef struct
{
    int32_t  index;
    uint16_t state;
    uint16_t al_status;
    uint16_t config_addr;
    uint16_t alias_addr;
    uint32_t vendor_id;
    uint32_t product_code;
    uint32_t revision;
    uint16_t output_bits;
    uint16_t input_bits;
    uint32_t output_bytes;
    uint32_t input_bytes;
    int32_t  output_offset;   /* offset in IOmap output area, -1 when not mapped */
    int32_t  input_offset;    /* offset in IOmap input area,  -1 when not mapped */
    uint16_t has_dc;
    uint16_t dc_active;
    uint32_t mbx_l;
    uint32_t mbx_rl;
    char     name[64];        /* UTF-8, NUL terminated */
} ecat_slave_info_t;

typedef struct
{
    int32_t mapped;
    int32_t io_size;
    int32_t output_bytes;
    int32_t input_bytes;
    int32_t outputs_wkc;
    int32_t inputs_wkc;
    int32_t expected_wkc;
    int32_t slave_count;
    int32_t has_dc_count;
    int32_t dc_active_count;
    int64_t dc_time_ns;
} ecat_pdo_info_t;

typedef struct
{
    int32_t  direction;       /* 0 = TX (master -> wire), 1 = RX (wire -> master) */
    int32_t  length;          /* full Ethernet frame length in bytes */
    int64_t  timestamp;       /* QPC ticks captured in the NIC send/recv path */
    uint8_t  data[ECAT_CAPTURE_MAX_FRAME];
} ecat_frame_t;

/* Library / bridge information */
ECAT_API const char* ecat_bridge_version(void);

/* Adapter enumeration: writes "name\tdesc\n" UTF-8 lines.
 * Returns bytes written (excluding NUL), or negative required capacity if too small. */
ECAT_API int ecat_list_adapters(char* out, int out_cap);

/* Master lifecycle */
ECAT_API int  ecat_open(const char* ifname, char* err, int err_cap);
ECAT_API void ecat_close(void);
ECAT_API int  ecat_is_open(void);

/* Bus scan (ecx_config_init) and slave information */
ECAT_API int ecat_scan(char* err, int err_cap);
ECAT_API int ecat_read_states(char* err, int err_cap);
ECAT_API int ecat_get_slave(int index, ecat_slave_info_t* out);

/* PDO mapping / process data */
ECAT_API int ecat_map_pdo(ecat_pdo_info_t* out, char* err, int err_cap);
ECAT_API int ecat_get_pdo_info(ecat_pdo_info_t* out);
ECAT_API int ecat_set_state(int slave, int target_state, int timeout_ms,
                            int* actual_state, int* al_code,
                            char* err, int err_cap);
ECAT_API int ecat_cycle(const uint8_t* out, int out_len, int timeout_us,
                        uint8_t* in, int in_cap, int* in_len, int* wkc);
ECAT_API int ecat_get_dc(int* has_dc_count, int* dc_active_count, int64_t* dc_time_ns);

/* SDO (CoE) read / write; returns 1 on success, 0 on failure. */
ECAT_API int ecat_sdo_read(int slave, uint16_t index, uint8_t sub, int timeout_ms,
                           uint8_t* buf, int cap, int* size, uint32_t* abort_code,
                           char* err, int err_cap);
ECAT_API int ecat_sdo_write(int slave, uint16_t index, uint8_t sub, int timeout_ms,
                            const uint8_t* data, int size, uint32_t* abort_code,
                            char* err, int err_cap);

/* Passive raw frame capture ring (filled from SOEM win32 send/recv path) */
ECAT_API void ecat_capture_set_enabled(int enabled);
ECAT_API int  ecat_capture_is_enabled(void);
ECAT_API void ecat_capture_clear(void);
ECAT_API int  ecat_capture_drain(ecat_frame_t* out, int max_frames, int* dropped);

/* Internal hook called by the patched SOEM nicdrv.c (not for P/Invoke). */
void soem_bridge_capture_frame(int direction, const uint8_t* data, int length);

#ifdef __cplusplus
}
#endif

#endif /* ECAT_SOEM_BRIDGE_H */