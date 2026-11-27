/* ps2_config.h - build configuration and symbol export for the plugin.
 *
 * Build the library with PS2_BUILD defined (CMake does this). Shared builds
 * export only the PS2_API symbols, which is what Unity's [DllImport] binds
 * to. Define PS2_STATIC for static builds (iOS / WebGL, where Unity links
 * plugins statically and uses "__Internal"). */
#ifndef PS2_CONFIG_H
#define PS2_CONFIG_H

#if defined(PS2_STATIC)
#  define PS2_API
#elif defined(_WIN32) || defined(__CYGWIN__)
#  ifdef PS2_BUILD
#    define PS2_API __declspec(dllexport)
#  else
#    define PS2_API __declspec(dllimport)
#  endif
#elif defined(__GNUC__) || defined(__clang__)
#  define PS2_API __attribute__((visibility("default")))
#else
#  define PS2_API
#endif

/* Callbacks use the C calling convention; on 32-bit Windows make it explicit
 * so C# delegates marshal correctly. */
#if defined(_WIN32) && !defined(_WIN64)
#  define PS2_CALL __cdecl
#else
#  define PS2_CALL
#endif

#endif
