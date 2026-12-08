# Windows code signing

The current DualWave setup and portable application are unsigned. SmartScreen may warn about a downloaded file with no established reputation, and Windows or organization policy may block it. SHA-256 checksums verify that files match the candidate; a trusted Authenticode signature is the evidence for publisher identity.

If trusted signing is configured, sign the application before creating the ZIP and installer, then sign the completed installer. Verify the signature and its timestamp with Windows, regenerate checksums, and rerun the deployment checks on those exact signed files. Keep signing credentials outside the repository and packages.
