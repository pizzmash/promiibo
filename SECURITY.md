# Reporting security issues

Use GitHub private vulnerability reporting if enabled by the repository owner. Otherwise request a private contact from the maintainer without publishing sensitive details. Use synthetic reproductions. Never attach keys, tag images, device paths, UIDs, raw captures, memory dumps or personal identifiers.

Only pass trusted local executables to the external verifier. The verifier receives both input file paths. The runtime only opens local inputs. The distribution build fetches the upstream amiitool r2 release and checks its SHA-256 digest before extracting it.
