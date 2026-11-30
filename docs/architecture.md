# Architecture

Program dispatches scan, probe, status and offline verify. Usb resolves present Windows interfaces, owns the native handles and performs bounded bulk exchanges. Protocol constructs only the two read-only queries, validates firmware and status responses and defines the geometric NTAG215 user-page boundary. That boundary alone never authorizes a write.

Files validates key record boundaries, type-string termination, magic size, physical image size and UID check bytes before invoking a user-selected amiitool in strict decrypt mode. Files stay open read-only with write sharing disabled during verification. Decrypted output goes to the Windows null device. Console diagnostics omit paths, payloads and UIDs. Neither successful format validation nor a matching HMAC proves physical tag writability.

Future work after physical traces: a cancellable NFC session with explicit transitions for polling, tag change, page reads and verification. A later desktop UI can invoke it off the UI thread. No GUI has been built ahead of hardware validation.

The WinForms desktop frontend calls the same command dispatcher on a worker task. The GUI posts sanitized messages to the UI thread. Only one operation runs at a time. Closing during an operation is deferred by cancelling the close request. File verification and preparation use amiitool binary file mode through per-call, current-user ACL named pipes for keys, input and output. Native helper arguments reference only ephemeral pipe names. Keys, cleartext, the source BIN and prepared bytes are not written to temporary files. The optional explicit external-verifier CLI overload follows its original file-based path.
