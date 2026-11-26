cmake_minimum_required(VERSION 3.13)
project(ps2 C)

# Unity native plugin:
#   desktop / Android: shared library (ps2.dll, libps2.so, ps2.bundle via PS2_MACOS_BUNDLE)
#   iOS / WebGL:       static library, imported with [DllImport("__Internal")]
option(PS2_SHARED        "Build a shared library (plugin)"            ON)
option(PS2_BUGFIXES      "Use the disassembly's bug fixes"             OFF)
option(PS2_MACOS_BUNDLE  "On macOS, build a .bundle for Unity"         ON)
option(PS2_TESTS         "Build the test program"                      ON)

file(GLOB PS2_SOURCES src/game/*.c src/data/*.c)

if(PS2_SHARED)
  if(APPLE AND PS2_MACOS_BUNDLE AND NOT IOS)
    add_library(ps2 MODULE ${PS2_SOURCES})
    set_target_properties(ps2 PROPERTIES BUNDLE TRUE)
  else()
    add_library(ps2 SHARED ${PS2_SOURCES})
  endif()
  target_compile_definitions(ps2 PRIVATE PS2_BUILD)
else()
  add_library(ps2 STATIC ${PS2_SOURCES})
  target_compile_definitions(ps2 PUBLIC PS2_STATIC)
endif()

target_include_directories(ps2 PUBLIC include)
set_target_properties(ps2 PROPERTIES
  C_STANDARD 11 C_STANDARD_REQUIRED ON
  C_VISIBILITY_PRESET hidden            # export only PS2_API symbols
  POSITION_INDEPENDENT_CODE ON)
if(PS2_BUGFIXES)
  target_compile_definitions(ps2 PUBLIC PS2_BUGFIXES=1)
endif()
if(MSVC)
  target_compile_options(ps2 PRIVATE /W3)
else()
  target_compile_options(ps2 PRIVATE -Wall -Wextra -Wno-unused-parameter)
endif()

if(PS2_TESTS AND NOT PS2_SHARED)
  add_executable(run_tests tests/run_tests.c)
  target_link_libraries(run_tests ps2)
endif()
