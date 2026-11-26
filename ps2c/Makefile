CC      ?= cc
CFLAGS  ?= -std=c11 -O2 -Wall -Wextra -Wno-unused-parameter -MMD -MP
CPPFLAGS += -Iinclude -DPS2_STATIC
SRC     := $(wildcard src/game/*.c) $(wildcard src/data/*.c)
OBJ     := $(SRC:.c=.o)

all: libps2.a tests/run_tests

libps2.a: $(OBJ)
	ar rcs $@ $^

tests/run_tests: tests/run_tests.c libps2.a
	$(CC) $(CFLAGS) $(CPPFLAGS) -o $@ $^

test: tests/run_tests
	./tests/run_tests

# Build with the disassembly's bug fixes turned on
bugfixes:
	$(MAKE) clean
	$(MAKE) CPPFLAGS="-Iinclude -DPS2_STATIC -DPS2_BUGFIXES=1"

clean:
	rm -f $(OBJ) $(OBJ:.o=.d) libps2.a tests/run_tests tests/*.d

.PHONY: all test clean bugfixes
-include $(OBJ:.o=.d)
