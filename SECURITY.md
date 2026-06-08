# Security Policy

## Supported Versions

The main branch is the supported development line.

## Reporting A Vulnerability

Please do not open a public issue for a vulnerability. Use GitHub private vulnerability reporting if it is enabled on the repository, or contact the maintainer directly through the repository owner profile.

Include:

- A concise description of the issue.
- Steps to reproduce.
- Impact and affected versions or commits, if known.
- Any relevant logs, screenshots, or proof-of-concept details.

## Scope Notes

MusicQuest serves static media from `wwwroot` and can read browser-selected local files through browser APIs. Do not treat this app as a secure media vault; it is a player UI for files the server or browser already has permission to access.
