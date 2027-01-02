# MISG Blood Experiment

This directory is an isolated experiment. It does not replace or modify the production C#/.NET application.

## Version

The initial development release tag is `blood-v0.0.1-dev`. Future development builds can use the same `blood-v*` tag pattern.

To create a release:

1. Open the repository's **Tags** page or create a new tag in GitHub.
2. Set the tag name to `blood-v0.0.1-dev`.
3. Select `experiment/blood-runtime` as the target branch.
4. Create and push the tag.

GitHub Actions runs the Windows Blood build and smoke test for the tagged commit. If all steps pass, it creates a GitHub prerelease named after the tag and attaches `misg-blood-smoke.exe`. The tag must point to the Blood experiment branch; tagging another branch will build that other branch's contents instead.

## Toolchain

The experiment pins Blood v0.0.30. This is an early pre-alpha release. Windows x86-64 support is experimental, and the upstream project explicitly says not to use its unaudited crypto/TLS implementations in production.

The GitHub Actions workflow downloads the official Windows archive, verifies its SHA-256 digest, and runs the compiler checks and smoke test.

## Scope

- Verify that Blood can be installed and invoked on a Windows runner.
- Compile a minimal standalone program.
- Measure compiler/build viability before considering any MISG component.
- Keep the existing C# application and all production workflows unchanged.

No production code is migrated by this experiment.
