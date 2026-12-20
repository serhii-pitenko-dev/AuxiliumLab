---
name: web-research
description: Research a technical question on the web (library, framework, API, version, licensing, cloud service) and return a sourced answer. Use when an answer depends on facts that may have changed.
---
# Web research

1. Restate the question in one line and list what must be verified.
2. Prefer primary sources: official docs, release notes, source repositories, specifications. Use blogs and forums only to find leads, then confirm in a primary source.
3. Check versions and dates; note when a source is older than the version in use.
4. For a question about a specific library (e.g. MudBlazor), first find the version the project uses (`*.csproj`, `Directory.Packages.props`, `package.json`, `requirements.txt`) and match every source to it. Then look in this order, stopping when the question is answered:
   1. This repo: how the library is already used; existing code may already solve it.
   2. The library's official examples or demo site (standard usage patterns).
   3. Official documentation and API reference.
   4. GitHub issues (open and closed) and release notes, for bugs and unexpected behavior.
5. Answer with:
   - Short answer first.
   - Each claim labeled: documented (with link) / experimentally verified / assumption.
   - Conflicts between sources, and which one you trust and why.
   - A small experiment to settle anything still uncertain.
