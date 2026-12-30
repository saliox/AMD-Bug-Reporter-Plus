# AMD Bug Reporter+ | Diffusion gratuite, revente interdite. Voir LICENSE.
# Mainteneur uniquement. La clé privée reste dans le magasin de clés Windows.
param([Parameter(Mandatory=$true)][string]$Archive)
$ErrorActionPreference = 'Stop'
$fichier = Get-Item -LiteralPath $Archive
if ($fichier.Name -cnotin @('AMD-Bug-Reporter-Plus-Windows-x64.zip','Sentinelle-Windows-x64.zip','AMD-Bug-Reporter-Plus-Linux.pyz','AMD-Bug-Reporter-Plus-Linux.deb') -or $fichier.LinkType) {
    throw 'Archive de publication attendue.'
}
$source = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'src\MisesAJour.cs'))
$module = [regex]::Match($source,'const string Module="([A-Za-z0-9+/=]+)"').Groups[1].Value
$cle = [Security.Cryptography.CngKey]::Open('Sentinelle.GitHub.Release.v1')
try {
    $rsa = [Security.Cryptography.RSACng]::new($cle)
    if ([Convert]::ToBase64String($rsa.ExportParameters($false).Modulus) -cne $module) {
        throw 'Clé de publication différente de la clé publique attendue.'
    }
    $donnees = [IO.File]::ReadAllBytes($fichier.FullName)
    $signature = $rsa.SignData($donnees,[Security.Cryptography.HashAlgorithmName]::SHA256,
        [Security.Cryptography.RSASignaturePadding]::Pkcs1)
    $flux = [IO.File]::Open($fichier.FullName+'.sig',[IO.FileMode]::CreateNew,[IO.FileAccess]::Write)
    try { $flux.Write($signature,0,$signature.Length) } finally { $flux.Dispose() }
} finally {
    if ($rsa) { $rsa.Dispose() }
    $cle.Dispose()
}
