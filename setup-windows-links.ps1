# Recria o caminho Windows\Mods usado pelo executável em Windows\NiceStudio.exe.
# A pasta real e versionada dos mods fica na raiz do projeto: ..\Mods.
$ErrorActionPreference = "Stop"

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$modsPath = Join-Path $root "Mods"
$windowsPath = Join-Path $root "Windows"
$linkPath = Join-Path $windowsPath "Mods"

if (-not (Test-Path -LiteralPath $modsPath -PathType Container)) {
    throw "A pasta Mods não foi encontrada em: $modsPath"
}
if (-not (Test-Path -LiteralPath $windowsPath -PathType Container)) {
    throw "A pasta Windows não foi encontrada em: $windowsPath"
}

$expected = [IO.Path]::GetFullPath($modsPath).TrimEnd("\")
if (Test-Path -LiteralPath $linkPath) {
    $item = Get-Item -LiteralPath $linkPath -Force
    if (($item.Attributes -band [IO.FileAttributes]::ReparsePoint) -and $item.Target) {
        $actualTarget = [string]$item.Target
        if (-not [IO.Path]::IsPathRooted($actualTarget)) {
            $actualTarget = Join-Path $windowsPath $actualTarget
        }
        $actual = [IO.Path]::GetFullPath($actualTarget).TrimEnd("\")
        if ($actual -ieq $expected) {
            Write-Output "Windows\Mods já aponta corretamente para a pasta raiz Mods."
            exit 0
        }
    }
    throw "Windows\Mods já existe e não é a junção esperada. Nada foi removido ou sobrescrito: $linkPath"
}

New-Item -ItemType Junction -Path $linkPath -Target $modsPath | Out-Null
$item = Get-Item -LiteralPath $linkPath -Force
$actualTarget = [string]$item.Target
if (-not [IO.Path]::IsPathRooted($actualTarget)) {
    $actualTarget = Join-Path $windowsPath $actualTarget
}
$actual = [IO.Path]::GetFullPath($actualTarget).TrimEnd("\")
if ($actual -ine $expected) {
    throw "A junção foi criada, mas a verificação do destino falhou."
}
Write-Output "Junção criada com sucesso:"
Write-Output "  $linkPath"
Write-Output "  -> $modsPath"
