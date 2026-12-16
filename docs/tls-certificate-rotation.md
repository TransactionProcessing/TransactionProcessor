# TLS certificate rotation

TransactionProcessor enables rotation through `TransactionProcessing.CertificateDefaults` at startup. The shared package checks for replacements every five seconds once the active certificate enters its expiry window. The default window is one hour. Replacements must be valid, have a matching private key and a verified supplied chain, and expire later than the active certificate.

The HTTPS listener on port 5002 uses the shared Kestrel defaults. New TLS handshakes use the accepted certificate. Existing connections continue using their original TLS session. Session resumption can retain the earlier authentication state.

## Deployment

- Keep the existing `ServiceOptions:KestrelOptions:Path` and `Password` configuration for PFX files. For PEM files, use `Path` and `KeyPath`.
- Renew and validate the certificate externally. Atomically replace the PFX at the configured path. For PEM, switch a directory symlink containing both the chain and key together.
- If the PFX password changes, update the secret provider before or alongside the file replacement. The provider must refresh values in the running process. Environment variables generally require a restart to change.
- Use HTTP/1.1 or HTTP/2 with the shared HTTPS defaults. Explicit endpoint certificates and HTTP/3 do not use this rotation mechanism.

## Operations

Monitor certificate expiry and reload warnings. An invalid or unavailable replacement leaves the active certificate in use and is retried. If renewal does not succeed before expiry, new handshakes can fail client validation. Restore a valid certificate at the configured path and check the rotation log. If the secret cannot be refreshed, restart the service after correcting the secret and certificate.

Rotation is enabled in code. The shared package also supports `ServiceOptions:KestrelOptions:ReloadBeforeExpiry` as a positive .NET time span to adjust the window through deployment configuration.
