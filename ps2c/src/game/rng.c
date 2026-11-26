/* rng.c - random number generator (asm: UpdateRNGSeed) */
#include "ps2.h"

uint32_t ps2_rng(Ps2Game *g)
{
    uint32_t seed = g->rng_seed;
    if (seed == 0)
        seed = 0x2A6D365A;                 /* reset value if the RNG is 0 */

    uint32_t d0  = seed;                   /* high word of d0 = old seed high word */
    uint32_t m   = seed * 41u;             /* ((s << 2) + s) << 3) + s */
    uint16_t lo  = (uint16_t)m;
    uint16_t hi  = (uint16_t)(m >> 16);
    uint16_t sum = (uint16_t)(lo + hi);

    d0 = (d0 & 0xFFFF0000u) | sum;
    g->rng_seed = ((uint32_t)sum << 16) | lo;
    g->rng_last = d0;
    return d0;
}
