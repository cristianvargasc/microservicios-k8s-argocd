<#
.SYNOPSIS
    Prueba de punta a punta en el clúster local: crea un pedido y verifica que Inventory lo confirme.

.DESCRIPTION
    Abre port-forward a Orders e Inventory, consulta el stock, crea un pedido del producto de demostración
    y espera a que pase de PendingInventory a Confirmed (o Rejected). Cierra los port-forward al terminar.
#>
$ErrorActionPreference = 'Stop'
$Namespace = 'commerce'
$ProductId = '11111111-1111-1111-1111-111111111111' # producto sembrado por Inventory

# Nombre del Service = <release>-<chart>. Con las Applications de Argo CD: commerce-orders-orders.
# Si no coincide, ver los nombres reales con: kubectl -n commerce get svc
$OrdersSvc    = 'commerce-orders-orders'
$InventorySvc = 'commerce-inventory-inventory'

$forwards = @()
try {
    $forwards += Start-Process kubectl -ArgumentList "-n $Namespace port-forward svc/$OrdersSvc 8081:80" -PassThru -WindowStyle Hidden
    $forwards += Start-Process kubectl -ArgumentList "-n $Namespace port-forward svc/$InventorySvc 8082:80" -PassThru -WindowStyle Hidden
    Start-Sleep -Seconds 4

    Write-Host '==> Stock inicial' -ForegroundColor Cyan
    Invoke-RestMethod http://localhost:8082/inventory | Format-Table -AutoSize

    Write-Host '==> Creando pedido (2 unidades)' -ForegroundColor Cyan
    $body = @{ productId = $ProductId; quantity = 2 } | ConvertTo-Json
    $order = Invoke-RestMethod -Method Post -Uri http://localhost:8081/orders -ContentType 'application/json' -Body $body
    Write-Host "Pedido $($order.id) creado con estado: $($order.status)"

    Write-Host '==> Esperando el resultado asíncrono de Inventory' -ForegroundColor Cyan
    $final = $null
    for ($i = 0; $i -lt 15; $i++) {
        Start-Sleep -Seconds 2
        $final = Invoke-RestMethod "http://localhost:8081/orders/$($order.id)"
        if ($final.status -ne 'PendingInventory') { break }
    }
    Write-Host "Estado final del pedido: $($final.status)" -ForegroundColor Green

    Write-Host '==> Stock después del pedido' -ForegroundColor Cyan
    Invoke-RestMethod http://localhost:8082/inventory | Format-Table -AutoSize
}
finally {
    $forwards | ForEach-Object { if ($_ -and -not $_.HasExited) { Stop-Process -Id $_.Id -Force } }
}
