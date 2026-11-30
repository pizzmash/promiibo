# Contributing

Run scripts/test.ps1 on Windows before submitting changes. Use synthetic fixtures generated in memory and review the staged diff for private data. Keep device I/O separate from pure parsing. Include sources and mark each hardware observation with the transport, firmware, command, expected response and observed result.

Experimental writes require established readback, tag identification and protection checks. Obtain explicit approval for any irreversible operation. Keep hardware results distinct from unit tests. Use English commit messages.
