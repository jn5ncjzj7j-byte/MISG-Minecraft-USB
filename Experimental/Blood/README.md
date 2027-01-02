# MISG Blood Experiment

This directory is an isolated experiment. It does not replace or modify the production C#/.NET application.

## Toolchain

The experiment pins Blood v0.0.30. This is an early pre-alpha release. Windows x86-64 support is experimental, and the upstream project explicitly says not to use its unaudited crypto/TLS implementations in production.

The GitHub Actions workflow downloads the official Windows archive, verifies its SHA-256 digest, and runs the compiler checks and smoke test.

## Scope

- Verify that Blood can be installed and invoked on a Windows runner.
- Compile a minimal standalone program.
- Measure compiler/build viability before considering any MISG component.
- Keep the existing C# application and all production workflows unchanged.

No production code is migrated by this experiment.
