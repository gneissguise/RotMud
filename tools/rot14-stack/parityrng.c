/*
 * Deterministic random()/srandom() shim for the parity comparison only.
 *
 * tools/parity.sh sets MUD_PARITY_SEED and LD_PRELOADs this library. The port's
 * ParityRandom implements the same 31-bit generator, so number_range() and the other C
 * helpers draw the same sequence. srandom() ignores its argument while the seed is set,
 * because init_mm() seeds from time(NULL) ^ getpid(); without the variable both functions
 * fall through to libc and the normal comparison stack is unchanged.
 */
#define _GNU_SOURCE

#include <dlfcn.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>

static uint64_t state;
static int enabled;
static int initialized;
static long (*real_random)(void);
static void (*real_srandom)(unsigned int);
static FILE *trace;

static void parity_init(void)
{
    if (initialized)
        return;

    initialized = 1;
    real_random = (long (*)(void))dlsym(RTLD_NEXT, "random");
    real_srandom = (void (*)(unsigned int))dlsym(RTLD_NEXT, "srandom");

    const char *seed = getenv("MUD_PARITY_SEED");

    if (seed != NULL && seed[0] != '\0')
    {
        state = strtoul(seed, NULL, 10) & 0x7fffffffUL;
        enabled = 1;

        const char *trace_path = getenv("MUD_PARITY_TRACE");

        if (trace_path != NULL && trace_path[0] != '\0')
            trace = fopen(trace_path, "w");
    }
}

long random(void)
{
    parity_init();

    if (!enabled)
        return real_random != NULL ? real_random() : 0;

    state = ((state * 1103515245UL) + 12345UL) & 0x7fffffffUL;

    if (trace != NULL)
    {
        fprintf(trace, "%llu\n", (unsigned long long)state);
        fflush(trace);
    }

    return (long)state;
}

void srandom(unsigned int seed)
{
    parity_init();

    if (!enabled)
    {
        if (real_srandom != NULL)
            real_srandom(seed);

        return;
    }

    (void)seed;
}
