# Security

Archive Explorer runs only on your own computer: it listens on the loopback address, protects its page with a
random token, reads your downloads without changing them and makes no network calls.

## Reporting a vulnerability

Please do not open a public issue. Use GitHub's private vulnerability reporting for this repository (Security tab,
"Report a vulnerability"). Describe what you found and how to reproduce it **with invented data only**; never attach
real downloads or capsules.

Examples of what is in scope: another website or program reading chats through the local server, a path outside the
capsule being read or written, a crafted download running code, or private data leaving the computer.

You will get an answer within a week. Fixes are released as a new version; the release notes say what was fixed.

## What the program does not protect

The capsule is an unencrypted copy of your chats. Keep it on an encrypted disk and out of shared or cloud-synced
folders.
