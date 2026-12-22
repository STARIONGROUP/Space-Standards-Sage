# Security policy

## Reporting a vulnerability

Please report a vulnerability privately, through GitHub's private vulnerability reporting: open the repository's **Security** tab and choose **Report a vulnerability**, or go to <https://github.com/STARIONGROUP/Space-Standards-Sage/security/advisories/new>.

Do not open a public issue, pull request or discussion for a vulnerability.

A useful report says:

- which part is affected and which version, as `standards-sage --version` shows it;
- the platform;
- what an attacker can do, and the steps or a proof of concept that show it;
- whether the issue is already public, or known to anyone else.

Leave out the text of a standard and the content of a project baseline.

## What happens next

The maintainers handle security reports on a best-effort basis; there is no stated response time. A report is acknowledged and discussed in the advisory. Once a fixed version is released, the advisory is published, and the reporter is credited unless they ask not to be. The disclosure date is agreed with the reporter.

## Supported versions

There is no release yet. Once there is, security fixes are made in the newest release only.

## Scope

In scope: the code in this repository, among it how standards and project baselines are read, stored and removed, the MCP server, and the GitHub Actions workflows. A way for a project baseline or the text of a standard to leave the user's machine through Standards Sage itself is in scope.

Out of scope, and best reported to their own maintainers: the standards and what they say, AI clients, and the answers a language model gives from the tools of Standards Sage.
