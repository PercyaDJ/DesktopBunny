# Builds DesktopBunny.exe and the portable ZIP with the compiler already included in Windows 10 and 11.
# No download. Two builds with the same compiler version give the same hashes.
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$out = Join-Path $root 'out'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
$package = New-Item -ItemType Directory -Path (Join-Path $out 'DesktopBunny')
Push-Location $root
try {
    $common = '/nologo', '/codepage:65001', '/warnaserror+', '/warn:4', '/optimize+', '/debug-', '/nostdlib-', '/noconfig', '/r:System.dll', '/r:System.Drawing.dll'
    $exe = Join-Path $package 'DesktopBunny.exe'
    $res = '/resource:src\sprites.bin,sprites.bin'
    & $csc $common $res /resource:src\bunny.ico,bunny.ico /target:winexe /platform:x64 /highentropyva+ /r:System.Windows.Forms.dll /win32icon:src\bunny.ico /win32manifest:src\app.manifest "/out:$exe" src\Texts.cs src\Sprites.cs src\Behavior.cs src\Native.cs src\Program.cs
    if ($LASTEXITCODE) { throw 'The program failed to compile' }

    # csc adds a date and a random identifier: replace them with fixed values.
    $o = [IO.File]::ReadAllBytes($exe)
    $latin = [Text.Encoding]::GetEncoding(28591)
    $pe = [BitConverter]::ToInt32($o, 0x3C)
    for ($i = 0; $i -lt 4; $i++) { $o[$pe + 8 + $i] = 0 }
    $t = $latin.GetString($o)
    $m = [regex]::Match($t, '<PrivateImplementationDetails>\{[0-9A-F-]{36}\}')
    if ($m.Success) { $z = $latin.GetBytes('<PrivateImplementationDetails>{00000000-0000-0000-0000-000000000000}'); [Array]::Copy($z, 0, $o, $m.Index, $z.Length) }
    $meta = $t.IndexOf('BSJB', [StringComparison]::Ordinal)
    $guid = $t.IndexOf("#GUID`0", $meta, [StringComparison]::Ordinal)
    $pos = $meta + [BitConverter]::ToInt32($o, $guid - 8)
    for ($i = 0; $i -lt 16; $i++) { $o[$pos + $i] = 0 }
    $h = [Security.Cryptography.SHA256]::Create().ComputeHash($o)
    [Array]::Copy($h, 0, $o, $pos, 16)
    [IO.File]::WriteAllBytes($exe, $o)

    & $csc $common $res /target:exe /r:System.Core.dll "/out:$out\Tests.exe" src\Texts.cs src\Sprites.cs src\Behavior.cs tests\Tests.cs
    if ($LASTEXITCODE) { throw 'The tests failed to compile' }
    & "$out\Tests.exe" $exe | Tee-Object -FilePath "$out\test-results.txt"
    if ($LASTEXITCODE) { throw 'Tests failed' }

    Copy-Item src\README.txt $package
    Copy-Item LICENSE (Join-Path $package 'LICENSE.txt')
    Add-Type -AssemblyName System.IO.Compression
    $zip = Join-Path $out 'DesktopBunny.zip'
    $stream = [IO.File]::Create($zip)
    $a = New-Object IO.Compression.ZipArchive $stream, ([IO.Compression.ZipArchiveMode]::Create)
    foreach ($f in 'DesktopBunny.exe', 'LICENSE.txt', 'README.txt') {
        $e = $a.CreateEntry("DesktopBunny/$f", [IO.Compression.CompressionLevel]::Optimal)
        $e.LastWriteTime = [DateTimeOffset]'2026-12-31T00:00:00Z'
        $s = $e.Open(); $c = [IO.File]::ReadAllBytes((Join-Path $package $f)); $s.Write($c, 0, $c.Length); $s.Dispose()
    }
    $a.Dispose(); $stream.Dispose()
    Get-FileHash $exe, $zip -Algorithm SHA256 | ForEach-Object { '{0}  {1}' -f $_.Hash.ToLower(), (Split-Path $_.Path -Leaf) } | Tee-Object -FilePath "$out\SHA256SUMS.txt"
}
finally { Pop-Location }
