---
paths:
  - "Native/**/*.c"
  - "Native/**/*.h"
  - "Native/**/*.cpp"
---

# Native C++ Port Discipline

**When porting C++ code from an upstream mod into TAOM (scene scripts or any other vendored native), audit the port from scratch. "Upstream worked" only means "produced correct output"; it does NOT mean the port is fit to ship in TAOM.**

The recurring failure mode: architectural changes (rename functions, change export signatures, retarget output path) consume the audit budget; behavioral preservation (logging, exception handling, lock balance) flies through unaudited ([RCA](../../docs/reviews/rca-native-skin-fixes-port-2026-05-26.md)).

Before you commit a C++ port, walk this checklist:

1. **Hot-path logging.** Every `OutputDebugString` / `fprintf` / `fputs` / `LogLine` call inside a function the engine calls per-frame / per-Face_mesh / per-agent must be sample-gated (atomic counter + summary on uninstall). Upstream debug logging is rarely audited; it's almost always a HIGH finding when it survives the port.
2. **SEH filter specificity.** `__except (EXCEPTION_EXECUTE_HANDLER)` is a code smell. Use `GetExceptionCode()` to narrow to the specific class you expect (typically `EXCEPTION_ACCESS_VIOLATION`); let heap corruption / stack overflow propagate to the OS crash dumper.
3. **Inter-function offsets.** Any computation like `helperFunc = mainFunc - 0xF6A0` is fragile across engine versions and must be replaced with an independent signature scan. The original NativeSkinFixes had one such offset for `NotifyPhysics`; the port replaced it with a 7th pattern.
4. **Atomic counters.** Any `static int counter` touched from a hook body is racy if the engine fires on multiple threads. Use `volatile LONG64` + `InterlockedIncrement64`.
5. **SRWLock balance.** Reads use `AcquireSRWLockShared`; writes use `AcquireSRWLockExclusive`. Verify both sides — upstream mods routinely take the exclusive lock for reads ("just in case") and silently serialise everything.
6. **Threads.** A DLL that starts a thread pins itself before `CreateThread` and keeps CRT streams out of that thread: `ExitProcess` ends it with any lock held ([lesson](../../docs/reviews/lessons/native-cpp-port.md)).
7. **Cost and reach of a hook body.** No heap allocation, no unbounded walk over engine memory, and no thread-local read inside a loop.
8. **A pattern scan is checked before it is written to:** exactly one match, and the expected bytes at the site.
9. Lenses 1 and 3 of `/deep-review` read this list for `.c`, `.cpp` and `.h` files; it is the only copy.
