#define _POSIX_C_SOURCE 200809L

#include <stdio.h>
#include <stdint.h>
#include <inttypes.h>
#include <time.h>

static int64_t monotonic_ns(void)
{
    struct timespec ts;

    if (clock_gettime(CLOCK_MONOTONIC, &ts) != 0)
    {
        return -1;
    }

    return (int64_t)ts.tv_sec * 1000000000LL
         + ts.tv_nsec;
}

int main(void)
{
    int64_t start = monotonic_ns();

    if (start < 0)
    {
        perror("clock_gettime");
        return 1;
    }

    struct timespec delay = {
        .tv_sec = 1,
        .tv_nsec = 0
    };

    if (nanosleep(&delay, NULL) != 0)
    {
        perror("nanosleep");
        return 1;
    }

    int64_t end = monotonic_ns();

    if (end < 0)
    {
        perror("clock_gettime");
        return 1;
    }

    printf("SLMScope Native Timing Probe\n");
    printf("clock=CLOCK_MONOTONIC\n");
    printf("start_ns=%" PRId64 "\n", start);
    printf("end_ns=%" PRId64 "\n", end);
    printf("elapsed_ns=%" PRId64 "\n", end - start);
    printf("elapsed_ms=%.3f\n",
           (double)(end - start) / 1000000.0);

    return 0;
}