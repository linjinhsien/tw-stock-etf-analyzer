# Design: requirement traceability

## Approach
A single PowerShell script, `tools/check-traceability.ps1`, with no dependencies beyond PowerShell 7.

```text
docs/requirements-ears.md  --(lines starting "- REQ-")-->  required IDs
tests/**/*.cs              --(any REQ-XXX-n text)------->  tested IDs
docs/manual-verification.md --(list items "- REQ-")----->  manual IDs

missing = required - tested - manual      -> exit 1 when not empty
unknown = tested - required               -> exit 1 when not empty
```

## Decisions
- Tests are matched by ID text, not by test name, because `<req>` tags in XML comments and test names both appear in the source.
- `bin` and `obj` folders are skipped so generated files do not count.
- A manual entry is a Markdown list item that starts with the ID, so the file stays readable and the script stays simple.
- The script reports; it does not edit any file.

## Verification
The script is the check for REQ-TST-1. Its output was run against the repository: 125 requirements, 117 covered by tests, 8 manual or deferred, exit 0.
