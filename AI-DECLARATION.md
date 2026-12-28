---
version: "0.1.2"
level: copilot
processes:
  design: hint
  implementation: hint
  testing: copilot
  documentation: none
  review: hint
  deployment: pair
---

This format is based on [AI-DECLARATION.md](https://ai-declaration.md/en/0.1.2).

## Notes

- The SourceGen package was human-written, built with the occasional guidance from Claude Code, using Anthropic's Claude Opus 5.5 model.
- Claude wrote the unit tests and found several edge case bugs throughout the development process, which were then fixed by hand.
