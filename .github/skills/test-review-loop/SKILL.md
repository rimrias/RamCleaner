---
name: test-review-loop
description: Review test coverage, rewrite test_review.md, add focused tests, and repeat verification until the RamCleaner test gate reaches A quality. Use for requests to expand tests, review missing test cases, or update test_review.md.
---

# RamCleaner Test Review Loop

Use this skill when requested to review test coverage or expand tests for this repository.

## Workflow

1. Inspect the solution and test project.
   - Read the production project and existing MSTest files under `RamCleaner.Tests/src`.
   - Read `test_review.md` and `review_template.md` if present.
   - Read `RamCleaner.Tests/RamCleaner.Tests.csproj` and CI coverage settings.
   - Check the native integration policy before selecting test cases.

2. Establish a baseline.
   - Run the test project with coverage.
   - Use the repository's existing VSTest command pattern:
     `dotnet test RamCleaner.Tests\RamCleaner.Tests.csproj --no-restore --collect:"XPlat Code Coverage" --results-directory TestResults`
   - Record test count, failures, skipped tests, line coverage, and branch coverage.
   - If coverage output has only one Cobertura report, use that report as the source of truth.

3. Identify meaningful gaps.
   - Prioritize behavior and risk, not line coverage alone.
   - Review CLI arguments, exit codes, injected output writers, strict/compatible INI behavior, threshold boundaries, region selection, batch continuation, exception propagation, privilege handling, and native-provider delegation.
   - Look for combinations and boundaries not represented in current tests.
   - Do not add tests that only restate implementation constants or simple accessors.
   - Do not execute destructive native memory cleaning in the normal test suite.
   - Use provider or operation interfaces to verify native calls and failure propagation.

4. Rewrite `test_review.md`.
   - Preserve a concise review structure:
     - review date and environment
     - baseline
     - review approach
     - prioritized missing tests
     - added tests
     - final measurements
     - release-gate/native-test policy
   - Add a priority and a direct link between each missing area and its test name.
   - Mark the review as A only when both overall coverage and repository-specific thresholds are satisfied.

5. Add or modify focused tests.
   - Prefer MSTest, existing test helpers, temporary INI files, and fake providers.
   - Cover one behavior per test and use `DataRow` only for meaningful equivalent cases.
   - Preserve existing names and conventions.
   - Avoid production changes unless a test exposes a confirmed defect; if so, make the smallest fix and retest it.

6. Repeat verification.
   - Run the targeted test project after edits.
   - Run all tests again after the final test additions.
   - Recalculate coverage from the final run.
   - Update `test_review.md` with final counts and coverage.

## RamCleaner Quality Gates

Treat the repository as an A-quality target when both apply:

- Overall line coverage is at least 85%.
- Overall branch coverage is at least 85%.

Also account for the thresholds enforced by CI in `.github/workflows/ci.yml`, including class-level and changed-line coverage gates. Do not weaken or bypass them.

If the documented A target is not reached:

- Identify the most valuable uncovered behavior.
- Add the smallest test set that covers the gap.
- Repeat the baseline and update loop.
- Stop only when the gate is met or a concrete native/environment constraint prevents further verification.

## Output Requirements

When this skill completes:

- `test_review.md` reflects the actual baseline and final measurements.
- Added tests are in the appropriate existing MSTest source files.
- The full test project passes.
- The coverage report is saved in `TestResults`.
- The final response summarizes added test names, final test count, and line/branch coverage.
