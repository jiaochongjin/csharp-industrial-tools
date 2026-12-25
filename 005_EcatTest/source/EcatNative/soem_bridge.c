/*
 * soem_bridge.c - flat C ABI over SOEM 1.4.0 for EcatTest
 *
 * Protocol / master logic comes entirely from SOEM 1.4.0 (GPLv2 with
 * linking exception). This file adds:
 *   - UTF-8 friendly adapter list / error strings
 *   - thread-agnostic process-data buffer + PDO info snapshot
 *   - passive raw TX/RX frame ring fed by patched osHW nicdrv.c
 */
#define ECAT_BRIDGE_EXPORTS
#define EC_VER1
#define WIN32_LEAN_AND_MEAN
#include <winsock2.h>
#include <windows.h>

#include <stdarg.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

#include "ethercat.h"
#include "oshw.h"
#include "soem_bridge.h"

#define ECAT_BRIDGE_VERSION "soem_bridge 1.0.0 / SOEM 1.4.0"
#define ECAT_IO_MAP_SIZE    (64 * 1024)   /* generous process-data image */
#define ECAT_CAPTURE_RING   8192          /* ~13 MB static ring, 50 ms drain interval */

typedef struct
{
    int32_t  direction;
    int32_t  length;
    int64_t  timestamp;
    uint8_t  data[ECAT_CAPTURE_MAX_FRAME];
} cap_entry_t;

static int       g_opened = 0;
static int       g_mapped = 0;
static int       g_io_size = 0;
static uint8_t   g_iomap[ECAT_IO_MAP_SIZE];

static cap_entry_t g_cap_ring[ECAT_CAPTURE_RING];
static CRITICAL_SECTION g_cap_cs;
static volatile LONG g_cap_head = 0;
static volatile LONG g_cap_tail = 0;
static volatile LONG g_cap_enabled = 1;
static volatile LONG g_cap_dropped = 0;

BOOL WINAPI DllMain(HINSTANCE hinstDLL, DWORD fdwReason, LPVOID lpReserved)
{
    (void)hinstDLL;
    (void)lpReserved;
    if (fdwReason == DLL_PROCESS_ATTACH)
    {
        InitializeCriticalSection(&g_cap_cs);
    }
    else if (fdwReason == DLL_PROCESS_DETACH)
    {
        DeleteCriticalSection(&g_cap_cs);
    }
    return TRUE;
}

static void set_error(char* err, int cap, const char* fmt, ...)
{
    if (err == NULL || cap <= 0)
    {
        return;
    }
    va_list args;
    va_start(args, fmt);
    vsnprintf(err, (size_t)cap, fmt, args);
    err[cap - 1] = '\0';
    va_end(args);
}

static void clear_soem_errors(void)
{
    ec_errort e;
    while (ecx_poperror(&ecx_context, &e))
    {
        /* drain */
    }
}

static uint32_t pop_abort_code(void)
{
    ec_errort e;
    uint32_t abort_code = 0;
    while (ecx_poperror(&ecx_context, &e))
    {
        if (e.AbortCode != 0)
        {
            abort_code = (uint32_t)e.AbortCode;
        }
    }
    return abort_code;
}

/* ------------------------------------------------------------------------- */
/* Raw frame capture hook (called from patched osHW win32 nicdrv.c)           */
/* ------------------------------------------------------------------------- */

void soem_bridge_capture_frame(int direction, const uint8_t* data, int length)
{
    if (InterlockedCompareExchange(&g_cap_enabled, 1, 1) == 0 || data == NULL || length <= 0)
    {
        return;
    }
    if (length > ECAT_CAPTURE_MAX_FRAME)
    {
        length = ECAT_CAPTURE_MAX_FRAME;
    }

    LARGE_INTEGER qpc;
    QueryPerformanceCounter(&qpc);

    EnterCriticalSection(&g_cap_cs);
    LONG head = g_cap_head;
    LONG next = (head + 1) % ECAT_CAPTURE_RING;
    if (next == g_cap_tail)
    {
        /* ring full: drop oldest frame */
        g_cap_tail = (g_cap_tail + 1) % ECAT_CAPTURE_RING;
        InterlockedIncrement(&g_cap_dropped);
    }
    cap_entry_t* entry = &g_cap_ring[head];
    entry->direction = direction ? 1 : 0;
    entry->length = length;
    entry->timestamp = (int64_t)qpc.QuadPart;
    memcpy(entry->data, data, (size_t)length);
    g_cap_head = next;
    LeaveCriticalSection(&g_cap_cs);
}

ECAT_API void ecat_capture_set_enabled(int enabled)
{
    InterlockedExchange(&g_cap_enabled, enabled ? 1 : 0);
}

ECAT_API int ecat_capture_is_enabled(void)
{
    return InterlockedCompareExchange(&g_cap_enabled, 1, 1) ? 1 : 0;
}

ECAT_API void ecat_capture_clear(void)
{
    EnterCriticalSection(&g_cap_cs);
    g_cap_head = 0;
    g_cap_tail = 0;
    InterlockedExchange(&g_cap_dropped, 0);
    LeaveCriticalSection(&g_cap_cs);
}

ECAT_API int ecat_capture_drain(ecat_frame_t* out, int max_frames, int* dropped)
{
    int count = 0;
    if (out == NULL || max_frames <= 0)
    {
        return 0;
    }

    EnterCriticalSection(&g_cap_cs);
    while (count < max_frames && g_cap_tail != g_cap_head)
    {
        LONG t = g_cap_tail;
        cap_entry_t* src = &g_cap_ring[t];
        ecat_frame_t* dst = &out[count];
        dst->direction = src->direction;
        dst->length = src->length;
        dst->timestamp = src->timestamp;
        memcpy(dst->data, src->data, (size_t)src->length);
        if (src->length < ECAT_CAPTURE_MAX_FRAME)
        {
            memset(dst->data + src->length, 0, (size_t)(ECAT_CAPTURE_MAX_FRAME - src->length));
        }
        g_cap_tail = (t + 1) % ECAT_CAPTURE_RING;
        count++;
    }
    if (dropped != NULL)
    {
        *dropped = (int)InterlockedExchange(&g_cap_dropped, 0);
    }
    LeaveCriticalSection(&g_cap_cs);
    return count;
}

/* ------------------------------------------------------------------------- */
/* Library info / adapters                                                    */
/* ------------------------------------------------------------------------- */

ECAT_API const char* ecat_bridge_version(void)
{
    return ECAT_BRIDGE_VERSION;
}

ECAT_API int ecat_list_adapters(char* out, int out_cap)
{
    ec_adaptert* list = oshw_find_adapters();
    if (list == NULL)
    {
        if (out != NULL && out_cap > 0)
        {
            out[0] = '\0';
        }
        return 0;
    }

    int needed = 0;
    ec_adaptert* cur = list;
    while (cur != NULL)
    {
        needed += (int)strlen(cur->name) + 1 + (int)strlen(cur->desc) + 1;
        cur = cur->next;
    }

    if (out == NULL || out_cap <= needed)
    {
        oshw_free_adapters(list);
        return needed + 1;
    }

    int pos = 0;
    cur = list;
    while (cur != NULL)
    {
        int n = snprintf(out + pos, (size_t)(out_cap - pos), "%s\t%s\n", cur->name, cur->desc);
        if (n < 0)
        {
            break;
        }
        pos += n;
        cur = cur->next;
    }
    out[pos] = '\0';
    oshw_free_adapters(list);
    return pos;
}

/* ------------------------------------------------------------------------- */
/* Master lifecycle / scan                                                    */
/* ------------------------------------------------------------------------- */

ECAT_API int ecat_is_open(void)
{
    return g_opened;
}

ECAT_API int ecat_open(const char* ifname, char* err, int err_cap)
{
    if (ifname == NULL || ifname[0] == '\0')
    {
        set_error(err, err_cap, "网口设备路径为空");
        return 0;
    }

    if (g_opened)
    {
        ecat_close();
    }

    int rc = ecx_init(&ecx_context, ifname);
    if (rc <= 0)
    {
        set_error(err, err_cap,
                  "无法打开网口（ecx_init=%d）。请确认已安装 Npcap（64 位）、以管理员权限运行或网卡未被其他抓包程序独占。",
                  rc);
        return 0;
    }

    g_opened = 1;
    g_mapped = 0;
    g_io_size = 0;
    memset(g_iomap, 0, sizeof(g_iomap));
    ecat_capture_clear();
    if (err != NULL && err_cap > 0)
    {
        err[0] = '\0';
    }
    return 1;
}

ECAT_API void ecat_close(void)
{
    if (g_opened)
    {
        ecx_close(&ecx_context);
    }
    g_opened = 0;
    g_mapped = 0;
    g_io_size = 0;
    memset(g_iomap, 0, sizeof(g_iomap));
}

ECAT_API int ecat_scan(char* err, int err_cap)
{
    if (!g_opened)
    {
        set_error(err, err_cap, "主站尚未打开网口");
        return -1;
    }

    g_mapped = 0;
    g_io_size = 0;
    memset(g_iomap, 0, sizeof(g_iomap));
    clear_soem_errors();

    /* SOEM 1.4.0 returns the initial detect-slave working counter here:
       -1/0 when no slave answered, >0 otherwise. The authoritative count is
       slavecount, which ecx_config_init resets and fills. */
    ecx_config_init(&ecx_context, TRUE);
    int count = *(ecx_context.slavecount);
    if (count < 0)
    {
        count = 0;
    }

    if (count > 0)
    {
        ecx_readstate(&ecx_context);
    }

    if (err != NULL && err_cap > 0)
    {
        err[0] = '\0';
    }
    return count;
}

ECAT_API int ecat_read_states(char* err, int err_cap)
{
    if (!g_opened)
    {
        set_error(err, err_cap, "主站尚未打开网口");
        return -1;
    }
    int count = *(ecx_context.slavecount);
    if (count > 0)
    {
        ecx_readstate(&ecx_context);
    }
    if (err != NULL && err_cap > 0)
    {
        err[0] = '\0';
    }
    return count;
}

ECAT_API int ecat_get_slave(int index, ecat_slave_info_t* out)
{
    if (out == NULL || index < 1 || index > *(ecx_context.slavecount))
    {
        return 0;
    }
    memset(out, 0, sizeof(*out));
    ec_slavet* sl = &ecx_context.slavelist[index];
    out->index = index;
    out->state = sl->state;
    out->al_status = sl->ALstatuscode;
    out->config_addr = sl->configadr;
    out->alias_addr = sl->aliasadr;
    out->vendor_id = sl->eep_man;
    out->product_code = sl->eep_id;
    out->revision = sl->eep_rev;
    out->output_bits = sl->Obits;
    out->input_bits = sl->Ibits;
    out->output_bytes = sl->Obytes;
    out->input_bytes = sl->Ibytes;
    out->output_offset = -1;
    out->input_offset = -1;
    out->has_dc = sl->hasdc ? 1 : 0;
    out->dc_active = sl->DCactive ? 1 : 0;
    out->mbx_l = sl->mbx_l;
    out->mbx_rl = sl->mbx_rl;

    if (g_mapped)
    {
        ec_groupt* grp = &ecx_context.grouplist[0];
        if (sl->outputs != NULL && sl->outputs >= g_iomap && sl->outputs < g_iomap + ECAT_IO_MAP_SIZE)
        {
            out->output_offset = (int32_t)(sl->outputs - g_iomap);
        }
        if (sl->inputs != NULL && grp->inputs != NULL &&
            sl->inputs >= grp->inputs && sl->inputs < g_iomap + ECAT_IO_MAP_SIZE)
        {
            out->input_offset = (int32_t)(sl->inputs - grp->inputs);
        }
    }

    strncpy(out->name, sl->name[0] ? sl->name : "", sizeof(out->name) - 1);
    out->name[sizeof(out->name) - 1] = '\0';
    return 1;
}

/* ------------------------------------------------------------------------- */
/* PDO mapping / process data / state                                         */
/* ------------------------------------------------------------------------- */

static void fill_pdo_info(ecat_pdo_info_t* out)
{
    memset(out, 0, sizeof(*out));
    out->mapped = g_mapped ? 1 : 0;
    out->io_size = g_io_size;
    out->slave_count = *(ecx_context.slavecount);
    int has_dc = 0, active_dc = 0;
    for (int i = 1; i <= *(ecx_context.slavecount); i++)
    {
        if (ecx_context.slavelist[i].hasdc)
        {
            has_dc++;
        }
        if (ecx_context.slavelist[i].hasdc && ecx_context.slavelist[i].DCactive)
        {
            active_dc++;
        }
    }
    out->has_dc_count = has_dc;
    out->dc_active_count = active_dc;
    out->dc_time_ns = ecx_context.DCtime ? *ecx_context.DCtime : 0;

    if (g_mapped)
    {
        ec_groupt* grp = &ecx_context.grouplist[0];
        out->output_bytes = (int32_t)grp->Obytes;
        out->input_bytes = (int32_t)grp->Ibytes;
        out->outputs_wkc = grp->outputsWKC;
        out->inputs_wkc = grp->inputsWKC;
        out->expected_wkc = grp->outputsWKC * 2 + grp->inputsWKC;
    }
}

static int map_pdo_internal(char* err, int err_cap)
{
    if (!g_opened)
    {
        set_error(err, err_cap, "主站尚未打开网口");
        return -1;
    }
    int count = *(ecx_context.slavecount);
    if (count <= 0)
    {
        set_error(err, err_cap, "总线上未发现从站，无法映射 PDO");
        return -1;
    }

    memset(g_iomap, 0, sizeof(g_iomap));
    g_mapped = 0;
    int io_size = ecx_config_map_group(&ecx_context, g_iomap, 0);
    if (io_size <= 0)
    {
        set_error(err, err_cap, "PDO 映射失败（IOmap 大小=%d）", io_size);
        return -1;
    }
    if (io_size > ECAT_IO_MAP_SIZE)
    {
        set_error(err, err_cap, "IOmap 大小 %d 超出桥接缓冲区上限 %d", io_size, ECAT_IO_MAP_SIZE);
        return -1;
    }

    g_mapped = 1;
    g_io_size = io_size;
    ecx_configdc(&ecx_context);

    if (err != NULL && err_cap > 0)
    {
        err[0] = '\0';
    }
    return io_size;
}

ECAT_API int ecat_map_pdo(ecat_pdo_info_t* out, char* err, int err_cap)
{
    int size = map_pdo_internal(err, err_cap);
    if (size < 0)
    {
        return -1;
    }
    if (out != NULL)
    {
        fill_pdo_info(out);
    }
    return size;
}

ECAT_API int ecat_get_pdo_info(ecat_pdo_info_t* out)
{
    if (out == NULL)
    {
        return 0;
    }
    fill_pdo_info(out);
    return 1;
}

ECAT_API int ecat_set_state(int slave, int target_state, int timeout_ms,
                            int* actual_state, int* al_code,
                            char* err, int err_cap)
{
    if (actual_state) *actual_state = 0;
    if (al_code) *al_code = 0;
    if (err != NULL && err_cap > 0) err[0] = '\0';

    if (!g_opened)
    {
        set_error(err, err_cap, "主站尚未打开网口");
        return 0;
    }
    int count = *(ecx_context.slavecount);
    if (count <= 0)
    {
        set_error(err, err_cap, "总线上未发现从站");
        return 0;
    }
    if (slave < 0 || slave > count)
    {
        set_error(err, err_cap, "从站序号 %d 超出范围 1..%d", slave, count);
        return 0;
    }

    uint16 target = (uint16)(target_state & 0x0f);
    if (target != EC_STATE_INIT && target != EC_STATE_PRE_OP &&
        target != EC_STATE_SAFE_OP && target != EC_STATE_OPERATIONAL)
    {
        set_error(err, err_cap, "不支持的目标状态 0x%X", target_state);
        return 0;
    }
    if (timeout_ms < 50) timeout_ms = 50;

    /* SAFE-OP / OP needs FMMU + SM configuration and the process-data image. */
    if (target >= EC_STATE_SAFE_OP && (!g_mapped || g_io_size <= 0))
    {
        if (map_pdo_internal(err, err_cap) < 0)
        {
            return 0;
        }
    }

    int need_frames = g_mapped && target == EC_STATE_OPERATIONAL;
    DWORD start = GetTickCount();
    int ok = 0;

    if (slave == 0)
    {
        ecx_context.slavelist[0].state = target;
        ecx_writestate(&ecx_context, 0);

        for (;;)
        {
            if (need_frames)
            {
                ecx_send_processdata(&ecx_context);
                ecx_receive_processdata(&ecx_context, 1000);
            }
            ecx_readstate(&ecx_context);

            int all_ok = 1;
            int first_bad = 0;
            for (int i = 1; i <= count; i++)
            {
                uint16 st = ecx_context.slavelist[i].state & 0x0f;
                if (st != target)
                {
                    all_ok = 0;
                    if (first_bad == 0)
                    {
                        first_bad = i;
                    }
                }
            }

            if (all_ok)
            {
                ok = 1;
                if (actual_state) *actual_state = target;
                if (al_code) *al_code = 0;
                break;
            }

            if ((int)(GetTickCount() - start) >= timeout_ms)
            {
                if (first_bad > 0)
                {
                    uint16 st = ecx_context.slavelist[first_bad].state & 0x0f;
                    uint16 al = ecx_context.slavelist[first_bad].ALstatuscode;
                    if (actual_state) *actual_state = st;
                    if (al_code) *al_code = al;
                    set_error(err, err_cap,
                              "从站 #%d 未进入目标状态（实际 0x%X，AL Status Code 0x%04X）",
                              first_bad, st, al);
                }
                else
                {
                    set_error(err, err_cap, "状态切换超时");
                }
                break;
            }
            Sleep(5);
        }
    }
    else
    {
        ecx_context.slavelist[slave].state = target;
        ecx_writestate(&ecx_context, (uint16)slave);

        for (;;)
        {
            if (need_frames)
            {
                ecx_send_processdata(&ecx_context);
                ecx_receive_processdata(&ecx_context, 1000);
            }
            int slice = 50;
            uint16 st = ecx_statecheck(&ecx_context, (uint16)slave, target, slice * 1000);
            uint16 al = ecx_context.slavelist[slave].ALstatuscode;

            if ((st & 0x0f) == target)
            {
                ok = 1;
                if (actual_state) *actual_state = target;
                if (al_code) *al_code = al;
                break;
            }

            if ((int)(GetTickCount() - start) >= timeout_ms)
            {
                if (actual_state) *actual_state = st & 0x0f;
                if (al_code) *al_code = al;
                set_error(err, err_cap,
                          "从站 #%d 未进入目标状态（实际 0x%X，AL Status Code 0x%04X）",
                          slave, st & 0x0f, al);
                break;
            }
        }
    }

    return ok;
}

ECAT_API int ecat_cycle(const uint8_t* out, int out_len, int timeout_us,
                        uint8_t* in, int in_cap, int* in_len, int* wkc)
{
    if (wkc) *wkc = 0;
    if (in_len) *in_len = 0;
    if (!g_opened || !g_mapped)
    {
        return 0;
    }

    ec_groupt* grp = &ecx_context.grouplist[0];
    if (out != NULL && out_len > 0 && grp->outputs != NULL)
    {
        int n = out_len < (int)grp->Obytes ? out_len : (int)grp->Obytes;
        if (n > 0)
        {
            memcpy(grp->outputs, out, (size_t)n);
        }
    }

    ecx_send_processdata(&ecx_context);
    int w = ecx_receive_processdata(&ecx_context, timeout_us > 0 ? timeout_us : 1000);
    if (wkc) *wkc = w;

    if (in != NULL && in_cap > 0 && grp->inputs != NULL)
    {
        int n = in_cap < (int)grp->Ibytes ? in_cap : (int)grp->Ibytes;
        if (n > 0)
        {
            memcpy(in, grp->inputs, (size_t)n);
        }
        if (in_len) *in_len = n;
    }
    return 1;
}

ECAT_API int ecat_get_dc(int* has_dc_count, int* dc_active_count, int64_t* dc_time_ns)
{
    int count = *(ecx_context.slavecount);
    int has_dc = 0, active_dc = 0;
    for (int i = 1; i <= count; i++)
    {
        if (ecx_context.slavelist[i].hasdc)
        {
            has_dc++;
            if (ecx_context.slavelist[i].DCactive)
            {
                active_dc++;
            }
        }
    }
    if (has_dc_count) *has_dc_count = has_dc;
    if (dc_active_count) *dc_active_count = active_dc;
    if (dc_time_ns) *dc_time_ns = ecx_context.DCtime ? *ecx_context.DCtime : 0;
    return 1;
}

/* ------------------------------------------------------------------------- */
/* SDO                                                                        */
/* ------------------------------------------------------------------------- */

ECAT_API int ecat_sdo_read(int slave, uint16_t index, uint8_t sub, int timeout_ms,
                           uint8_t* buf, int cap, int* size, uint32_t* abort_code,
                           char* err, int err_cap)
{
    if (size) *size = 0;
    if (abort_code) *abort_code = 0;
    if (err != NULL && err_cap > 0) err[0] = '\0';

    if (!g_opened)
    {
        set_error(err, err_cap, "主站尚未打开网口");
        return 0;
    }
    int count = *(ecx_context.slavecount);
    if (slave < 1 || slave > count)
    {
        set_error(err, err_cap, "从站序号 %d 无效（当前从站数 %d）", slave, count);
        return 0;
    }
    if (buf == NULL || cap <= 0)
    {
        set_error(err, err_cap, "SDO 读取缓冲区无效");
        return 0;
    }
    if (timeout_ms < 10) timeout_ms = 10;

    clear_soem_errors();
    int psize = cap;
    int wkc = ecx_SDOread(&ecx_context, (uint16)slave, index, sub, FALSE,
                          &psize, buf, timeout_ms * 1000);
    if (wkc > 0)
    {
        if (psize < 0) psize = 0;
        if (psize > cap) psize = cap;
        if (size) *size = psize;
        return 1;
    }

    uint32_t abort = pop_abort_code();
    if (abort_code) *abort_code = abort;
    if (abort != 0)
    {
        set_error(err, err_cap, "SDO 读取被从站中止（Abort Code 0x%08X）", abort);
    }
    else
    {
        set_error(err, err_cap,
                  "SDO 读取失败（WKC=0）。请确认从站处于 PRE-OP 及以上状态、支持 CoE 且邮箱配置正确。");
    }
    return 0;
}

ECAT_API int ecat_sdo_write(int slave, uint16_t index, uint8_t sub, int timeout_ms,
                            const uint8_t* data, int size, uint32_t* abort_code,
                            char* err, int err_cap)
{
    if (abort_code) *abort_code = 0;
    if (err != NULL && err_cap > 0) err[0] = '\0';

    if (!g_opened)
    {
        set_error(err, err_cap, "主站尚未打开网口");
        return 0;
    }
    int count = *(ecx_context.slavecount);
    if (slave < 1 || slave > count)
    {
        set_error(err, err_cap, "从站序号 %d 无效（当前从站数 %d）", slave, count);
        return 0;
    }
    if (data == NULL || size <= 0)
    {
        set_error(err, err_cap, "SDO 写入数据为空");
        return 0;
    }
    if (size > 1486)
    {
        set_error(err, err_cap, "SDO 写入数据长度 %d 超过单次上限 1486 字节", size);
        return 0;
    }
    if (timeout_ms < 10) timeout_ms = 10;

    clear_soem_errors();
    int wkc = ecx_SDOwrite(&ecx_context, (uint16)slave, index, sub, FALSE,
                           size, (void*)data, timeout_ms * 1000);
    if (wkc > 0)
    {
        return 1;
    }

    uint32_t abort = pop_abort_code();
    if (abort_code) *abort_code = abort;
    if (abort != 0)
    {
        set_error(err, err_cap, "SDO 写入被从站中止（Abort Code 0x%08X）", abort);
    }
    else
    {
        set_error(err, err_cap,
                  "SDO 写入失败（WKC=0）。请确认从站处于 PRE-OP 及以上状态、支持 CoE 且对象可写。");
    }
    return 0;
}