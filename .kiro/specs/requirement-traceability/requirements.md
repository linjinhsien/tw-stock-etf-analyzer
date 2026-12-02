# Requirement traceability (T-25)

## Introduction
Every requirement in `docs/requirements-ears.md` must be verified by a test or listed as manually verified. A developer needs one command that shows what is not.

## Requirements

### Requirement 1: List requirements without a test
**User story:** As a maintainer, I want to list requirement IDs that no test mentions, so that I can see coverage gaps before a release.

#### Acceptance criteria
1. WHEN the script runs, THE script SHALL read every `REQ-XXX-n` ID from `docs/requirements-ears.md`.
2. WHEN a `.cs` file under `tests/` contains an ID, THE script SHALL count that requirement as covered.
3. WHEN a requirement has no test and is not in `docs/manual-verification.md`, THE script SHALL list it and exit with code 1.
4. WHEN a test mentions an ID that is not in the requirements file, THE script SHALL list it as unknown and exit with code 1.
5. WHEN every requirement is covered or manual, THE script SHALL exit with code 0.
6. WHERE `-Json` is passed, THE script SHALL print the counts and lists as JSON.

### Requirement 2: Keep manual entries honest
**User story:** As a reviewer, I want manual entries to say why a test is not possible, so that the list is not used to hide gaps.

#### Acceptance criteria
1. THE file `docs/manual-verification.md` SHALL give a reason or a check for each ID it lists.
2. WHEN a manual check has not been done, THE entry SHALL say the result is not recorded.
