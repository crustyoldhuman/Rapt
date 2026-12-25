if ($PSScriptRoot) { Push-Location $PSScriptRoot }

$projectPath = "Rapt.csproj"

Write-Host "Select Build Target:"
Write-Host "1. Setup (Inno Installer) Only"
Write-Host "2. MSIX (Store & Sideload) Only"
Write-Host "3. Both"
$buildChoice = Read-Host "Enter your choice (1/2/3)"

if ($buildChoice -eq '1' -or $buildChoice -eq '3') {
    $outputDir = "BuildOutputs\Publish"
    if (!(Test-Path $outputDir)) { New-Item -ItemType Directory -Force -Path $outputDir | Out-Null } else { Remove-Item -Path "$outputDir\*" -Recurse -Force }

    Write-Host "============================================="
    Write-Host " 1. PUBLISHING DESKTOP BUILD (INSTALLER) "
    Write-Host "============================================="
    
    # Clear intermediate caches to prevent MSIX PackageType conflicts
    if (Test-Path "obj") { Remove-Item -Path "obj" -Recurse -Force }
    if (Test-Path "bin") { Remove-Item -Path "bin" -Recurse -Force }

    # WindowsPackageType=None forces an unpackaged build for the installer within a WinUI 3 single-project
    dotnet publish $projectPath -c Release -r win-x64 -o $outputDir --self-contained true -p:Platform=x64 -p:PublishProfile= -p:WindowsPackageType=None -p:WindowsAppSDKSelfContained=true

    if ($LASTEXITCODE -ne 0) {
        Write-Host "Error: dotnet publish failed with exit code $LASTEXITCODE. Skipping Inno Setup and symbol packaging."
    } else {
        Write-Host "Removing non-English locale folders..."
        $cultureSet = New-Object 'System.Collections.Generic.HashSet[string]' ([System.StringComparer]::OrdinalIgnoreCase)
        [System.Globalization.CultureInfo]::GetCultures([System.Globalization.CultureTypes]::AllCultures) | ForEach-Object {
            if ($_.Name) { [void]$cultureSet.Add($_.Name) }
        }
        Get-ChildItem -Path $outputDir -Directory | Where-Object {
            ($cultureSet.Contains($_.Name) -or $_.Name -like 'qps-*') -and $_.Name -notin @('en', 'en-US')
        } | Remove-Item -Recurse -Force

        $innoCmd = Get-Command "ISCC.exe" -ErrorAction SilentlyContinue
        $innoCandidates = @(
            if ($innoCmd) { $innoCmd.Source }
            "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
            "${env:ProgramFiles}\Inno Setup 6\ISCC.exe"
            "${env:LocalAppData}\Programs\Inno Setup 6\ISCC.exe"
        )
        $innoCompiler = $innoCandidates | Where-Object { $_ -and (Test-Path $_) } | Select-Object -First 1
        $innoScript = "Rapt_InnoSetup.iss"

        if ($innoCompiler) {
            Write-Host "Compiling Inno Setup Installer using: $innoCompiler"
            & $innoCompiler $innoScript
        } else {
            Write-Host "Error: Inno Setup 6 compiler (ISCC.exe) not found in PATH or standard install directories."
        }

        Write-Host "Zipping PDB symbols for Microsoft Store submission..."
        $symbolPath = "BuildOutputs\Rapt_Symbols.zip"
        if (Test-Path $symbolPath) { Remove-Item $symbolPath -Force }
        $pdbFiles = Get-ChildItem -Path $outputDir -Filter "*.pdb"
        if ($pdbFiles) {
            $pdbFiles | Compress-Archive -DestinationPath $symbolPath
        } else {
            Write-Host "Warning: No .pdb files found in $outputDir; skipping symbol zip."
        }
    }
}

if ($buildChoice -eq '2' -or $buildChoice -eq '3') {
    Write-Host ""
    Write-Host "============================================="
    Write-Host " 2. PUBLISHING MICROSOFT STORE BUILD (.MSIX) "
    Write-Host "============================================="
    
    # Clear intermediate caches to restore MSIX package configuration
    if (Test-Path "obj") { Remove-Item -Path "obj" -Recurse -Force }
    if (Test-Path "bin") { Remove-Item -Path "bin" -Recurse -Force }

    $appPackagesDir = "AppPackages"
    if (Test-Path $appPackagesDir) { Remove-Item -Path "$appPackagesDir\*" -Recurse -Force }

    $vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"

    if (Test-Path $vswhere) {
        $msbuildPath = & $vswhere -latest -requires Microsoft.Component.MSBuild -find MSBuild\**\Bin\MSBuild.exe | Select-Object -First 1
        
        if ($msbuildPath) {
            Write-Host "Found MSBuild at: $msbuildPath"
            Write-Host "Compiling MSIX Store Upload Package..."
            & $msbuildPath $projectPath /p:Configuration=Release /p:Platform=x64 /p:UapAppxPackageBuildMode=StoreUpload /p:AppxBundle=Always /p:GenerateAppxPackageOnBuild=true /p:AppxSymbolPackageEnabled=false /p:DebugType=portable /p:WindowsPackageType=MSIX /restore

            $publisher = $null
            if (Test-Path "Package.appxmanifest") {
                [xml]$manifestXml = Get-Content -Path "Package.appxmanifest" -Raw
                $publisher = $manifestXml.Package.Identity.Publisher
            }

            if (-not $publisher) {
                Write-Host "Error: Could not read Identity Publisher from Package.appxmanifest. Skipping sideload signing."
            } else {
                $cert = Get-ChildItem "Cert:\CurrentUser\My" | Where-Object { $_.Subject -eq $publisher } | Select-Object -First 1
                if (-not $cert) {
                    Write-Host "Generating missing test certificate for sideload signing..."
                    $cert = New-SelfSignedCertificate -Type Custom -Subject $publisher -KeyUsage DigitalSignature -FriendlyName "Rapt Sideload Cert" -CertStoreLocation "Cert:\CurrentUser\My" -TextExtension @("2.5.29.37={text}1.3.6.1.5.5.7.3.3", "2.5.29.19={text}")
                }

                Write-Host "Compiling MSIX Sideload Test Package..."
                & $msbuildPath $projectPath /p:Configuration=Release /p:Platform=x64 /p:UapAppxPackageBuildMode=SideloadOnly /p:AppxBundle=Always /p:GenerateAppxPackageOnBuild=true /p:AppxSymbolPackageEnabled=false /p:DebugType=portable /p:WindowsPackageType=MSIX /p:AppxPackageSigningEnabled=true /p:PackageCertificateThumbprint=$($cert.Thumbprint)

                $testDir = Get-ChildItem -Path "AppPackages" -Filter "*_Test" -Directory | Select-Object -First 1
                if ($testDir) {
                    $bundleFile = Get-ChildItem -Path $testDir.FullName -Filter "*.msix*" | Select-Object -First 1
                    $cerName = if ($bundleFile) { "$($bundleFile.BaseName).cer" } else { "Rapt.cer" }
                    Write-Host "Exporting matching public certificate ($cerName) to _Test folder..."
                    Export-Certificate -Cert $cert -FilePath "$($testDir.FullName)\$cerName" -Force | Out-Null
                }
            }
            
            $appPackagesDir = "AppPackages"
            if (Test-Path $appPackagesDir) {
                if (!(Test-Path "BuildOutputs")) { New-Item -ItemType Directory -Force -Path "BuildOutputs" | Out-Null }
                Write-Host "Moving MSIX packages to BuildOutputs folder..."
                Copy-Item -Path "$appPackagesDir\*" -Destination "BuildOutputs" -Recurse -Force
            } else {
                Write-Host "Warning: AppPackages folder not found. Check MSBuild output for packaging errors."
            }
            
        } else {
            Write-Host "Error: MSBuild.exe could not be found."
        }
    } else {
        Write-Host "Error: vswhere.exe not found."
    }
}

Write-Host ""
Write-Host "============================================="
Write-Host " ALL BUILDS COMPLETE "
Write-Host "============================================="

[System.Console]::Beep(523, 200) # C5
[System.Console]::Beep(659, 200) # E5
[System.Console]::Beep(784, 400) # G5

if ($PSScriptRoot) { Pop-Location }

Read-Host -Prompt "Press Enter to exit"