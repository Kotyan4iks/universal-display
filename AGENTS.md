# Universal Display

- Read `README.md`, `knowledge/02 Architecture/Architecture.md`, the shared roadmap, and the relevant module, protocol, and research notes before editing.
- Use the project's findings when the inputs and versions still apply. Record new discoveries and link defects to the affected modules.
- Keep content selection, execution, and control on the PC. The client presents authorized output and sends only explicitly permitted input.
- Keep platform adapters and transports behind documented interfaces. Preserve interoperability, profile migration, and existing functionality. Justify and document breaking changes.
- Keep production paths functional. Record absent or incomplete functionality in the roadmap and the known limitations.
- Use focused Git commits, branches for major changes, and stable tags only after acceptance testing. Preserve rollback paths and keep secrets and local SDKs out of Git.
- Test changes at their real entry points, record the actual commands and results, including failed builds, and update the status source. Reserve Verified for scenarios with observed evidence.
- Track resource use and dependency provenance, versions, and licenses. Check performance with representative hardware before claiming a target.
- Obtain authorization for changes to system security, driver installation, and destructive operations.
