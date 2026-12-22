# Uso:  .\publicar.ps1 1.0.1
param([Parameter(Mandatory)][string]$Versao)
$ErrorActionPreference = "Stop"

$repo = "https://github.com/Azevedo183/App-Gestao-GDRC"

# 1) Os testes têm de passar antes de publicar
dotnet test
if ($LASTEXITCODE -ne 0) { throw "Os testes falharam: não se publica." }

# 2) Compilar com o .NET incluído (o PC do clube não precisa de instalar nada)
if (Test-Path publish) { Remove-Item publish -Recurse -Force }
dotnet publish Gdrc.Desktop -c Release --self-contained -r win-x64 -o publish
if ($LASTEXITCODE -ne 0) { throw "A compilação falhou." }

# 3) Descarregar as versões anteriores, para o Velopack criar pacotes pequenos de atualização.
#    (Na primeira versão ainda não há releases: se der erro aqui, ignora.)
vpk download github --repoUrl $repo --token $env:GITHUB_TOKEN

# 4) Empacotar (cria o Setup.exe e os pacotes de atualização na pasta Releases)
vpk pack --packId GdrCepoesApp --packTitle "Gestão G.D.R. Cepões" `
         --packVersion $Versao --packDir publish --mainExe Gdrc.Desktop.exe `
         --icon Gdrc.Desktop\icone.ico

# 5) Publicar no GitHub
vpk upload github --repoUrl $repo --token $env:GITHUB_TOKEN `
         --tag "v$Versao" --releaseName "Versão $Versao" --publish
