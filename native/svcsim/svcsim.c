#define _POSIX_C_SOURCE 200809L

#include <stdio.h>
#include <stdlib.h>
#include <stdint.h>
#include <inttypes.h>
#include <string.h>
#include <ctype.h>
#include <time.h>
#include <errno.h>
#include <unistd.h>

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

static int valid_identifier(const char *value)
{
    size_t length = strlen(value);

    if (length == 0 || length > 64)
    {
        return 0;
    }

    for (size_t i = 0; i < length; i++)
    {
        unsigned char ch = (unsigned char)value[i];

        if (!isalnum(ch) && ch != '-' && ch != '_')
        {
            return 0;
        }
    }

    return 1;
}

static int sleep_ms(long milliseconds)
{
    struct timespec delay;

    delay.tv_sec = milliseconds / 1000;
    delay.tv_nsec = (milliseconds % 1000) * 1000000L;

    while (nanosleep(&delay, &delay) != 0)
    {
        if (errno != EINTR)
        {
            return -1;
        }
    }

    return 0;
}

static int emit_event(
    const char *component,
    const char *event,
    const char *run_id,
    int64_t timestamp)
{
    if (printf(
        "{\"schemaVersion\":\"1.1\","
        "\"runId\":\"%s\","
        "\"source\":\"qnx-native-simulator\","
        "\"component\":\"%s\","
        "\"event\":\"%s\","
        "\"timestampNs\":%" PRId64 ","
        "\"clock\":\"CLOCK_MONOTONIC\","
        "\"pid\":%ld}\n",
        run_id,
        component,
        event,
        timestamp,
        (long)getpid()) < 0)
    {
        return -1;
    }

    return fflush(stdout);
}

int main(int argc, char *argv[])
{
    int64_t started = monotonic_ns();

    if (started < 0)
    {
        perror("clock_gettime");
        return 1;
    }

    if (argc != 4)
    {
        fprintf(
            stderr,
            "Usage: svcsim <component-name> <delay-ms> <run-id>\n"
        );

        return 1;
    }

    const char *component = argv[1];
    const char *run_id = argv[3];

    if (!valid_identifier(component))
    {
        fprintf(stderr, "Invalid component name.\n");
        return 1;
    }

    if (!valid_identifier(run_id))
    {
        fprintf(stderr, "Invalid run ID.\n");
        return 1;
    }

    char *end = NULL;

    errno = 0;

    long delay_ms = strtol(argv[2], &end, 10);

    if (errno != 0 ||
        end == argv[2] ||
        *end != '\0' ||
        delay_ms < 0 ||
        delay_ms > 60000)
    {
        fprintf(
            stderr,
            "Delay must be between 0 and 60000 milliseconds.\n"
        );

        return 1;
    }

    if (emit_event(
        component,
        "started",
        run_id,
        started) != 0)
    {
        perror("emit_event");
        return 1;
    }

    if (sleep_ms(delay_ms) != 0)
    {
        perror("nanosleep");
        return 1;
    }

    int64_t ready = monotonic_ns();

    if (ready < 0)
    {
        perror("clock_gettime");
        return 1;
    }

    if (emit_event(
        component,
        "ready",
        run_id,
        ready) != 0)
    {
        perror("emit_event");
        return 1;
    }

    return 0;
}