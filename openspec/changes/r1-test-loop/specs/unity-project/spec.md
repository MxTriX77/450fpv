# Spec Delta

## MODIFIED Requirements

### Requirement: EditMode tests run in batchmode
The EditMode test run SHALL include the project's own EditMode assembly and the part of the sim package's tests that only the editor can prove: its Golden and Determinism categories (LOG-04, TST-05). The rest of the sim package's tests SHALL run in the .NET suite only. The EditMode run SHALL finish in one run and SHALL pass.

#### Scenario: EditMode run passes
- **WHEN** `tools/test.ps1 editmode` runs, which starts `& $env:UNITY -batchmode -nographics -projectPath unity -runTests -testPlatform EditMode -testResults Logs/editmode.xml -logFile -` with the category filter
- **THEN** it exits 0, and the results file lists the `DetMath` test as passed

#### Scenario: One run completes
- **WHEN** `tools/test.ps1 editmode` runs on the dev machine
- **THEN** it finishes in one run, the results file holds a result for every selected test, and the golden flights are among them, run on Mono
