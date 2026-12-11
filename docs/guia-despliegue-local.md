# Guía de despliegue local (kind + Argo CD)

Levanta todo el flujo GitOps en un clúster Kubernetes local: Argo CD lee este repositorio y despliega
RabbitMQ, Orders e Inventory. Las imágenes las construye el pipeline de GitHub Actions y se descargan de GHCR.

## Cómo encajan las piezas

```
git push (cambio en src/)
  -> GitHub Actions: compila, prueba, construye y publica la imagen en ghcr.io
  -> el pipeline actualiza el tag en charts/*/values.yaml (commit del bot)
  -> Argo CD detecta el commit y sincroniza el clúster
  -> Kubernetes descarga la imagen de GHCR y la ejecuta
```

| Carpeta | Contenido |
|---|---|
| `charts/orders`, `charts/inventory` | Charts de Helm. `values.yaml` = defaults; `values-dev.yaml` y `values-prod.yaml` = overrides por entorno |
| `k8s/rabbitmq` | RabbitMQ para el clúster (broker de eventos) |
| `argocd/apps` | Applications de Argo CD (una por componente) |
| `scripts` | `local-up.ps1`, `local-test.ps1`, `local-down.ps1` |

Las Applications de Argo CD usan `values-dev.yaml`. Para otro entorno, cambiar `valueFiles` a `values-prod.yaml`.

## Requisitos

- Windows con **Docker Desktop** en ejecución (recomendado: 8 GB de RAM libres).
- **kind** y **kubectl**:

```powershell
winget install Kubernetes.kind
winget install Kubernetes.kubectl
```

Con Chocolatey: `choco install kind kubernetes-cli`. Después, abrir una terminal nueva.

- Los paquetes `commerce-orders` y `commerce-inventory` de GHCR deben ser **públicos**.

## Pasos

1. Clonar el repositorio y abrir PowerShell en su raíz:

```powershell
git clone https://github.com/cristianvargasc/microservicios-k8s-argocd.git
cd microservicios-k8s-argocd
```

2. Levantar el entorno (crea el clúster, instala Argo CD, genera los Secrets y registra las aplicaciones):

```powershell
.\scripts\local-up.ps1
```

Si PowerShell bloquea el script: `powershell -ExecutionPolicy Bypass -File .\scripts\local-up.ps1`.

3. Esperar a que todo quede en `Synced` / `Healthy` (1 a 3 minutos):

```powershell
kubectl -n argocd get applications
kubectl -n commerce get pods
```

4. Probar el flujo de punta a punta (crea un pedido y espera la confirmación de Inventory):

```powershell
.\scripts\local-test.ps1
```

Resultado esperado: el pedido pasa de `PendingInventory` a `Confirmed` y el stock baja en 2 unidades.

5. Abrir la interfaz de Argo CD:

```powershell
kubectl -n argocd port-forward svc/argocd-server 8443:443
```

Entrar a https://localhost:8443 con el usuario `admin`. La contraseña inicial:

```powershell
kubectl -n argocd get secret argocd-initial-admin-secret -o jsonpath="{.data.password}" | % { [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($_)) }
```

6. Eliminar todo al terminar:

```powershell
.\scripts\local-down.ps1
```

## Demostrar el despliegue por commit (para el video)

1. Hacer un cambio pequeño en `src/` (por ejemplo, un texto en un endpoint) y subirlo a `main`.
2. En GitHub, pestaña *Actions*: el workflow compila, prueba, publica la imagen y hace el commit `chore(gitops): deploy <sha>`.
3. En Argo CD, la aplicación pasa a `OutOfSync` y se sincroniza sola con el nuevo tag.
4. En el clúster: `kubectl -n commerce get pods` muestra el pod reiniciado con la imagen nueva.

## Diagnóstico rápido

| Síntoma | Qué revisar |
|---|---|
| Pod en `ImagePullBackOff` | Los paquetes de GHCR deben ser públicos y el tag de `values.yaml` debe existir. |
| Pod de Orders o Inventory en `CreateContainerConfigError` | Falta el Secret `commerce-broker`. Volver a ejecutar `local-up.ps1`. |
| Pods sanos pero el pedido queda en `PendingInventory` | Ver los logs: `kubectl -n commerce logs deploy/rabbitmq` y los del servicio. Verificar que RabbitMQ esté `Running`. |
| `local-test.ps1` no encuentra el Service | Ver los nombres reales con `kubectl -n commerce get svc` y ajustarlos en el script. |
| Application de Argo en `Unknown` o con error de repositorio | El repositorio debe ser público y la URL de `argocd/apps/*.yaml` correcta. |

## Pasar a la nube

Cuando haya un clúster en la nube (GKE, AKS, EKS): instalar Argo CD, crear los Secrets `commerce-broker` y
`rabbitmq-credentials` en el namespace `commerce`, usar `values-prod.yaml` en las Applications y reemplazar
el RabbitMQ de `k8s/rabbitmq` por el servicio de mensajería gestionado que se elija.
