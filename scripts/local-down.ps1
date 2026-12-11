<#
.SYNOPSIS
    Elimina el clúster kind local (y con él Argo CD, los Secrets y todas las aplicaciones).
#>
$ErrorActionPreference = 'Stop'
kind delete cluster --name commerce
