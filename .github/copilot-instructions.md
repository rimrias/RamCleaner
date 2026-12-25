# Copilot Repository Instructions

## Project

- `RamCleaner` is a C# / .NET 10 Windows application.
- Keep changes focused, surgical, and compatible with the existing MSTest and provider-based test architecture.
- Follow existing naming, namespace, file organization, nullable, and `TreatWarningsAsErrors` conventions.
- Preserve public behavior unless the requested change explicitly changes it.

## Development

- Prefer existing helpers and interfaces over adding duplicate logic.
- Make no unrelated refactoring or formatting-only changes.
- Do not edit generated, `bin`, or `obj` files.
- Keep production and test changes in the appropriate existing projects and folders.

## Tests

- Use the MSTest project at `RamCleaner.Tests/RamCleaner.Tests.csproj`.
- Prefer focused, deterministic tests with temporary files or injected fake providers.
- Verify observable behavior, arguments, call counts, exit codes, output streams, and exception propagation.
- Do not perform destructive real-memory cleaning in regular tests.
- Use fake native providers for native API argument and failure verification.
- Real OS, privilege, and working-set integration checks must remain opt-in or follow the existing CI integration script.

## Validation

- Run the narrowest relevant test set during development.
- Before completion, run the full test project and collect coverage for behavior changes.
- Run formatting verification when source formatting is changed or when a repository-wide validation is required.
- Respect coverage gates in `.github/workflows/ci.yml`; do not lower thresholds to make validation pass.
- Report the exact test count and final line/branch coverage after test changes.

## Test Review Workflow

For requests to review or expand tests, use the `test-review-loop` skill and update `test_review.md`.

When using that workflow:

1. Establish a measured baseline.
2. Rewrite `test_review.md` with prioritized gaps.
3. Add focused tests based on that plan.
4. Run the full test project and coverage collection again.
5. Update `test_review.md` with final measurements.

## Safety

- Never expose secrets or credentials.
- Avoid commands that delete broad directories or perform unrestricted process-wide cleanup.
- Clearly distinguish normal tests from opt-in native integration checks.
