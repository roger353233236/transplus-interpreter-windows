param([switch]$Test)
$ErrorActionPreference='Stop'
$root=$PSScriptRoot
$dist=Join-Path $root 'dist'
[IO.Directory]::CreateDirectory($dist)|Out-Null
$csc=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(!(Test-Path -LiteralPath $csc)){throw 'The Windows .NET Framework C# compiler is required.'}
$app=Join-Path $dist 'TransPlusInterpreter.exe'
$setup=Join-Path $dist 'TransPlus-Interpreter-Setup-0.12.exe'
$input=@('Core.cs','UI.cs','InterpreterBoard.cs','Audio.cs','Loopback.cs')|ForEach-Object{Join-Path $root "src\$_"}
& $csc /nologo /target:winexe /optimize+ /codepage:65001 "/out:$app" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Web.Extensions.dll /reference:System.Security.dll @input
if($LASTEXITCODE -ne 0){throw 'Application build failed.'}
& $csc /nologo /target:winexe /optimize+ /codepage:65001 "/out:$setup" "/resource:$app,TransPlus.Payload" /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:Microsoft.CSharp.dll (Join-Path $root 'src\Setup.cs')
if($LASTEXITCODE -ne 0){throw 'Installer build failed.'}
if($Test){
 $p=Start-Process -FilePath $app -ArgumentList '--self-test' -WindowStyle Hidden -Wait -PassThru
 if($p.ExitCode -ne 0){throw 'Application offline test failed.'}
 $p=Start-Process -FilePath $setup -ArgumentList '--self-test' -WindowStyle Hidden -Wait -PassThru
 if($p.ExitCode -ne 0){throw 'Installer offline test failed.'}
}
Get-Item -LiteralPath $app,$setup | Select-Object Name,Length

