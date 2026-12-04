# StyleCop enforcement — SDD 0011

- Feature: `stylecop-enforcement`
- Status: Approved
- Approved design: Draft Git blob `508a07443e63331a037fb80af6a6a8279e65a79f`, approved by the user.
- PRD: Not applicable. This design specifies C# build checks, not product behavior.
- PRD source revision: Not applicable.
- Codebase inspected at: `dbf91dc5362c773dc949973d34cbd5185e90e68a`
- Related PRDs/SDDs: [Project standards: Naming](0001-project-standards.md#naming).

## Context and constraints

The [solution](../../Unrolld.sln) has three application projects and two test projects. All five target .NET 10.
The C# code uses [C# 14 extension blocks](../../src/Unrolld.Api/Helpers/DeveloperStubUiExtensions.cs).
[AGENTS.md](../../AGENTS.md#git-conventions) requires `dotnet format Unrolld.sln` before each commit.
The inspected revision has no shared analyzer configuration and no CI workflow.

## Decisions and alternatives

| Decision | Rationale and trade-offs | User-confirmed answer or explicitly adopted source |
|---|---|---|
| Use StyleCop and built-in .NET analyzers for selected [Microsoft C# conventions](https://learn.microsoft.com/en-us/dotnet/csharp/fundamentals/coding-style/coding-conventions). Keep existing project conventions. | StyleCop does not cover every convention. Some StyleCop defaults differ from project conventions. | Option 1A and confirmed design. |
| Apply the same rules to handwritten application and test code. Exclude generated code. | Tests follow the same style. Generated files do not need manual changes after regeneration. | Option 2A and confirmed design. |
| Fix existing violations and make selected diagnostics errors in the same change. | The first build with the new rules can pass without a warning-only phase. | Option 3A and confirmed design. |
| Keep the existing format step. Do not add a separate CI workflow. | The solution build applies the rules without a separate command. | Confirmed design and `AGENTS.md`. |

## Components and data

- Use one root `.editorconfig` for shared style options and rule severities.
- Set the style for file-scoped namespaces and `using` directives before the namespace. Follow the [project naming rules](0001-project-standards.md#naming).
- Use `StyleCop.Analyzers` only at build time. Use [built-in .NET style rules](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/) where StyleCop does not cover a selected convention.
- Exclude generated files, including EF Core migration designer files and model snapshots. Keep handwritten migration code in scope.

## Contracts and access control

A violation of a selected rule in handwritten C# code makes `dotnet build Unrolld.sln` fail.
Set the selected diagnostics to error. Do not make all warnings errors.
There are no changes to API contracts, access control, or runtime data.

## Migration and rollout

Ship the analyzer configuration, style corrections, and error severities in one change.
Do not change application behavior, test assertions, or database migration operations during cleanup.
No database migration or deployment step is necessary.

## Requirements coverage and verification

There is no business PRD. These checks apply to the build configuration.

| Technical criterion | Design section | Planned verification |
|---|---|---|
| The analyzers support the solution's C# syntax. | Components and data. | Build the solution in the project devenv shell. Check that the analyzers do not report errors on valid C# 14 extension blocks. |
| Selected rules fail the build in application and test code. | Contracts and access control. | Add a temporary violation for each analyzer in an application project and a test project. Check the diagnostic IDs and the failed builds. Remove the temporary changes. |
| Generated files remain out of scope. | Components and data. | In temporary copies, add the same violations to a migration designer and a model snapshot. Check that the build reports no selected diagnostics for those files. |
| The cleanup preserves behavior. | Migration and rollout. | Review the cleanup diff. Run `dotnet build Unrolld.sln` and `dotnet test Unrolld.sln` after removing all temporary changes. |

## Open questions and risks

No design questions remain open.
Builds enforce only the rules in the [implementation record](#implementation-record), not all Microsoft C# conventions.

## Implementation sequence

1. Check StyleCop compatibility with the solution's C# 14 syntax.
2. Record the compatible package version and selected rule IDs for review.
3. Configure StyleCop and the built-in style analyzers for all five projects.
4. Add the shared rule settings and generated-file exclusions to `.editorconfig`.
5. Correct existing violations in handwritten code without changing behavior.
6. Set the selected diagnostics to error.
7. Run the planned verification checks.

## Implementation record

This section records the implementation. It is not part of the approved draft.
It supersedes the earlier build-only check contract and the instruction not to
make all warnings errors. The approved design sections above stay unchanged.

- [The shared rule settings](../../.editorconfig) import the C# and shared .NET
  style and naming settings from dotnet/docs commit
  `657306b1f59a35e9bcf1d7905bd9ee02174075b6`. Only constant naming, outside-namespace
  usings, and file-scoped namespaces have higher severity than that source.
- Native `IDE1006` rules require PascalCase for namespaces, types, methods,
  properties, events, visible fields, and all constant fields. Interface names
  require `I` followed by PascalCase. On SDK `10.0.201`, the constant rule takes
  precedence over the optional nonpublic static-field prefix rule. Private
  nonconstant static and instance field prefixes remain suggestions.
- The CI formatter checks native naming and whitespace rules. Run
  `dotnet format Unrolld.sln --severity error` before each commit. CI runs
  `dotnet format Unrolld.sln --verify-no-changes --no-restore --severity error`.
  `IDE0055` appears as `WHITESPACE`. These formatter checks replace `SA1027`,
  `SA1302`, and `SA1500`; builds alone do not enforce native naming or whitespace.
- [Shared build settings](../../Directory.Build.props) enable SDK style analyzers
  and use `StyleCop.Analyzers` 1.3.180. All StyleCop categories are disabled except
  `SA1300`, which is an error. Native naming rules do not check enum members, and
  the installed Sonar analyzer accepts lowercase enum members. `SA1300` retains
  this coverage and also checks other element initials. It has no enum-only scope.
  `SA0001` stays suppressed; XML file generation is not required.
- `SA1300`, `IDE0065` (using placement), and `IDE0161` (namespace style) fail builds.
  The formatter also checks these error-level diagnostics.
- Shared build settings use `AnalysisMode=Recommended`,
  `SonarAnalyzer.CSharp` 10.38.0.16364, and `TreatWarningsAsErrors=true` for all
  projects. Compiler and analyzer warnings fail Debug and Release builds.
  Warning promotion does not make warning-level formatter diagnostics errors.
- `CA1848` is off for C# files. Logs use direct `ILogger` calls instead of
  separate source-generated methods for each message.
- Generated EF Core designer files and model snapshots stay out of analyzer
  scope. Handwritten migrations stay in scope. Existing narrow exceptions for
  test names, EF search expressions, and the empty migration stay unchanged.
  Run the formatter on editable migration files after EF Core creates them.
