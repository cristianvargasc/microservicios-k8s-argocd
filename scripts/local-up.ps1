<#
.SYNOPSIS
    Levanta el entorno local completo: clúster kind, Argo CD, secretos y las aplicaciones GitOps.

.DESCRIPTION
    1. Crea el clúster kind "commerce" (si no existe).
    2. Instala Argo CD.
    3. Crea el namespace "commerce" y los Secrets del broker con una contraseña generada
       (nada de credenciales queda en Git).
    4. Registra las Applications de Argo CD (rabbitmq, orders, inventory).
       A partir de ahí Argo CD sincroniza todo desde el repositorio Git.

    Requisitos: Docker en ejecución, kind y kubectl en el PATH. Ver docs/guia-despliegue-local.md.
#>
$ErrorActionPreference = 'Stop'
$ClusterName = 'commerce'
$Namespace   = 'commerce'
$ArgoInstall = 'https://raw.githubusercontent.com/argoproj/argo-cd/v2.13.3/manifests/install.yaml'
$Root        = Split-Path -Parent $PSScriptRoot

function Assert-Tool([string]$Name) {
    if (-not (Get-Command $Name -ErrorAction SilentlyContinue)) {
        throw "No se encontró '$Name' en el PATH. Revisa los requisitos en docs/guia-despliegue-local.md."
    }
}

Assert-Tool docker
Assert-Tool kind
Assert-Tool kubectl

docker info *> $null
if ($LASTEXITCODE -ne 0) { throw 'Docker no está en ejecución. Inicia Docker Desktop e inténtalo de nuevo.' }

Write-Host '==> 1/4 Clúster kind' -ForegroundColor Cyan
$existing = kind get clusters 2>$null
if ($existing -contains $ClusterName) {
    Write-Host "El clúster '$ClusterName' ya existe; se reutiliza."
} else {
    kind create cluster --name $ClusterName
    if ($LASTEXITCODE -ne 0) { throw 'No se pudo crear el clúster kind.' }
}
kubectl config use-context "kind-$ClusterName" | Out-Null

Write-Host '==> 2/4 Argo CD' -ForegroundColor Cyan
kubectl create namespace argocd --dry-run=client -o yaml | kubectl apply -f -
# --server-side: los CRDs de Argo CD son demasiado grandes para el apply normal.
kubectl apply -n argocd --server-side --force-conflicts -f $ArgoInstall
if ($LASTEXITCODE -ne 0) { throw 'No se pudo instalar Argo CD.' }
kubectl -n argocd rollout status deployment/argocd-server --timeout=300s
if ($LASTEXITCODE -ne 0) { throw 'argocd-server no quedó disponible a tiempo.' }

Write-Host '==> 3/4 Namespace y Secrets del broker' -ForegroundColor Cyan
kubectl create namespace $Namespace --dry-run=client -o yaml | kubectl apply -f -
$secretExists = kubectl -n $Namespace get secret rabbitmq-credentials -o name 2>$null
if ($secretExists) {
    Write-Host 'Los Secrets del broker ya existen; no se regeneran.'
} else {
    # Contraseña alfanumérica: así no necesita escape dentro de la URL amqp://
    $password = [guid]::NewGuid().ToString('N')
    kubectl -n $Namespace create secret generic rabbitmq-credentials `
        --from-literal=RABBITMQ_DEFAULT_USER=commerce `
        --from-literal=RABBITMQ_DEFAULT_PASS=$password
    kubectl -n $Namespace create secret generic commerce-broker `
        --from-literal=EventBus__RabbitMqConnectionString="amqp://commerce:$password@rabbitmq:5672"
}

Write-Host '==> 4/4 Applications de Argo CD' -ForegroundColor Cyan
kubectl apply -f (Join-Path $Root 'argocd/apps/rabbitmq.yaml')
kubectl apply -f (Join-Path $Root 'argocd/apps/orders.yaml')
kubectl apply -f (Join-Path $Root 'argocd/apps/inventory.yaml')

Write-Host ''
Write-Host 'Listo. Argo CD está sincronizando desde Git.' -ForegroundColor Green
Write-Host 'Ver el estado:        kubectl -n argocd get applications'
Write-Host 'Ver los pods:         kubectl -n commerce get pods'
Write-Host 'Interfaz de Argo CD:  kubectl -n argocd port-forward svc/argocd-server 8443:443  (https://localhost:8443, usuario admin)'
Write-Host 'Contraseña de admin:  kubectl -n argocd get secret argocd-initial-admin-secret -o jsonpath="{.data.password}" | % { [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($_)) }'
Write-Host 'Probar el flujo:      .\scripts\local-test.ps1'
