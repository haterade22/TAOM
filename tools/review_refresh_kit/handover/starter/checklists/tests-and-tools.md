# Checklist: gates, scripts and tools

A script that damages data, or a gate that passes a broken state, does it in silence. Read each script whole, with its tests.

Scripts that write:
1. **TT-1** Every check that can refuse runs before the first write. Nothing is written without an explicit flag, and nothing outside the repository
   without a path that a flag names.
2. **TT-2** A backup before a destructive write, in a place where nothing loads or ships it. A second run changes nothing.
3. **TT-3** Encoding and line ends stay as they were. A transformed file is parsed before it is written.
4. **TT-4** A pattern matches what it must and nothing longer. A generated file changes through its generator.

Gates and checks:
5. **TT-5** **Clean without looking:** can it pass when a folder is missing, a path is wrong, a filter matches nothing, an import fails? It must say so
   and must not exit 0. When the file it guards is missing, that is a failure, not a skip.
6. **TT-6** **The same input as the consumer:** every spelling, file kind and place that the real reader accepts. Where else can the wrong thing be?
   Put the fault there on a copy and run the gate.
7. **TT-7** **An independent truth:** expected values and candidates do not come from the code, the list or the report that is being checked.
8. **TT-8** **Both directions:** a test that it fails on the broken state, and one that it passes the good state. Each documented exit code is reached.
9. **TT-9** **Less strict than before:** run the old and the new version over the same real inputs and explain each one that passes now. An exemption
   names the fact that excuses the item, not only its name.
10. **TT-10** Input from outside never becomes a command line, an unsafe deserialisation or an environment variable.

OUTPUT: each finding as file:line, severity (HIGH when a gate can pass a broken state or a writer can damage data), what you ran or read, the
correction, the test that proves it.
