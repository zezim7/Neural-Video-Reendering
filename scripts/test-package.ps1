param([Parameter(Mandatory = $true)][string]$Directory, [switch]$Installer)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
function Invoke-Setup([string]$File, [string]$Arguments, [int]$ExpectedExit = 0) {
    $setup = Start-Process -FilePath $File -ArgumentList $Arguments -PassThru
    if (!$setup.WaitForExit(180000)) { $setup.Kill(); throw "Tempo esgotado em $File." }
    if ($setup.ExitCode -ne $ExpectedExit) { throw "Falha em $File ($($setup.ExitCode))." }
}
foreach ($vendor in 'NVIDIA', 'AMD') {
    $temp = Join-Path ([IO.Path]::GetTempPath()) ("VideoNR-package-" + [Guid]::NewGuid().ToString('N'))
    $app = $null
    try {
        if ($Installer) {
            $exe = (Resolve-Path (Join-Path $Directory "VideoNR-$vendor-Setup-win-x64.exe")).Path
            $scope = if ($vendor -eq 'NVIDIA') { '/CURRENTUSER' } else { '/ALLUSERS' }
            $options = $scope + ' /VERYSILENT /SUPPRESSMSGBOXES /NORESTART /DIR="' + $temp + '"'
            Invoke-Setup $exe $options
            # Reinstall over an existing version and verify that a missing file is repaired.
            Remove-Item (Join-Path $temp 'Engine.exe')
            Invoke-Setup $exe $options
            $other = if ($vendor -eq 'NVIDIA') { 'AMD' } else { 'NVIDIA' }
            $otherSetup = (Resolve-Path (Join-Path $Directory "VideoNR-$other-Setup-win-x64.exe")).Path
            # Inno exits with 7 when PrepareToInstall blocks an incompatible update.
            Invoke-Setup $otherSetup $options 7
            Write-Host "Troca direta de $vendor para $other bloqueada em $scope."
        } else {
            $zip = Resolve-Path (Join-Path $Directory "VideoNR-$vendor-win64.zip")
            [IO.Compression.ZipFile]::ExtractToDirectory($zip.Path, $temp)
        }
        foreach ($item in 'VideoNR.exe', 'Engine.exe', 'README.pt-BR.md', 'docs/screenshots/editor-timeline.png') {
            if (!(Test-Path (Join-Path $temp $item))) { throw "Arquivo ausente: $item" }
        }
        $app = Start-Process (Join-Path $temp 'VideoNR.exe') -WorkingDirectory $temp -PassThru
        $label = [Windows.Automation.PropertyCondition]::new(
            [Windows.Automation.AutomationElement]::NameProperty, "Pacote $vendor instalado")
        $deadline = [DateTime]::UtcNow.AddSeconds(45)
        $found = $false
        do {
            Start-Sleep -Milliseconds 400
            $app.Refresh()
            if ($app.HasExited) { throw "VideoNR.exe encerrou durante a abertura do pacote $vendor." }
            if ($app.MainWindowHandle -ne [IntPtr]::Zero) {
                $window = [Windows.Automation.AutomationElement]::FromHandle($app.MainWindowHandle)
                $found = $null -ne $window.FindFirst([Windows.Automation.TreeScope]::Descendants, $label)
            }
        } until ($found -or [DateTime]::UtcNow -ge $deadline)
        if (!$found) { throw "A janela não identificou o motor $vendor do pacote." }
        Write-Host "Pacote $vendor abriu e selecionou o motor instalado."
    } finally {
        if ($app -and !$app.HasExited) {
            [void]$app.CloseMainWindow()
            if (!$app.WaitForExit(5000)) { $app.Kill(); $app.WaitForExit() }
        }
        $uninstaller = Join-Path $temp 'unins000.exe'
        if ($Installer -and (Test-Path $uninstaller)) {
            Invoke-Setup $uninstaller '/VERYSILENT /SUPPRESSMSGBOXES /NORESTART'
            foreach ($item in 'Engine.exe', 'VideoNR.exe', 'motor') {
                if (Test-Path (Join-Path $temp $item)) { throw "Restou $item após desinstalação." }
            }
        }
        if (Test-Path $temp) { Remove-Item -Recurse -Force $temp }
    }
}
