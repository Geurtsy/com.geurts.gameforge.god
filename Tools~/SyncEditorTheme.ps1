[CmdletBinding()]
param([string]$CompanionRoot, [switch]$Check)
$ErrorActionPreference = 'Stop'
throw 'Commandments tooling now uses God ForgeEditorTheme directly. Companion 0.15.0 is a passive compatibility adapter and has no generated theme. Use the immutable God 0.28.1 maintenance tool only when maintaining a historical Companion release. BigBang retains its own generated subset and parity tool.'
