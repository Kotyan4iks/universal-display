# UD-003 Schannel server key

- Description and affected modules. Windows TLS startup closed the socket for a valid pinned peer. [[Security]], [[Protocol]], [[Session Manager]].
- Root cause and dependencies. Schannel did not accept a key created only for the in-memory certificate. Windows and .NET SslStream own the native key lifecycle. [Microsoft SslStream guidance](https://learn.microsoft.com/en-us/dotnet/core/extensions/sslstream-troubleshooting).
- Reproduction and status. Run the Core TLS suite with an ephemeral server certificate on Windows. The server reports missing credentials and the peer sees EOF. Resolved with the key-loading path in [HostCertificate.cs](../../src/UniversalDisplay.Core/HostCertificate.cs).
- Solution and test results. Store the certificate material with CurrentUser DPAPI, load the PKCS#12 into the temporary Windows user-key context without adding trust, and dispose it with the Host. The real TLS suite and Java interop passed.
- Related changes and regression risks. See [[Build Attempts]]. A misplaced EphemeralKeySet or a sandbox without access to the user's key context would restore the failure.
