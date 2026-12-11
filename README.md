# CommercePlatform: pedidos e inventario

La guia completa para desarrolladores, pruebas locales y despliegue en Kubernetes/nube esta en [`docs/guia-tecnica-despliegue.pdf`](docs/guia-tecnica-despliegue.pdf). La fuente HTML editable esta en [`docs/guia-tecnica-despliegue.html`](docs/guia-tecnica-despliegue.html).

## Que resuelve

La actividad del PDF evalua un microservicio dockerizado, Kubernetes, charts de Helm, Argo CD y CI/CD activado por commits. El proyecto implementa un flujo pequeño pero demostrable de comercio:

1. **Orders** recibe un pedido, lo persiste como `PendingInventory` y publica `commerce.order-placed`.
2. **Inventory** consume el evento, reserva unidades de forma idempotente y persiste el resultado.
3. Inventory publica `commerce.inventory-reservation-completed`; Orders cambia el pedido a `Confirmed` o `Rejected`.

Los dos servicios tienen despliegue y base de datos separados. RabbitMQ es el broker predeterminado para desarrollo local. El mismo puerto de arquitectura hexagonal se puede configurar para Kafka o Azure Service Bus sin tocar dominio ni aplicación.

## Arquitectura

En cada servicio las dependencias apuntan hacia el dominio:

```text
Orders.Api / Inventory.Api
    -> Application -> Domain
    -> Infrastructure (EF Core + SQLite)
    -> Messaging (adaptador configurable) -> Messaging.Abstractions

BuildingBlocks/Contracts define los eventos compartidos.
```

`Domain` contiene reglas del pedido/inventario; `Application` orquesta casos de uso y define puertos; `Infrastructure` implementa persistencia; `Api` compone dependencias, expone HTTP y ejecuta consumidores de eventos.

SQLite con volúmenes persistentes simplifica la demostración. Mantener una sola replica por servicio; para una carga real con varias replicas, reemplazar SQLite por PostgreSQL u otro motor servidor. Ambos servicios guardan sus eventos en un **outbox transaccional** junto con el cambio de negocio; un worker publica y reintenta los eventos. La entrega es al menos una vez, por eso la reserva de inventario es idempotente.

## Ejecutar localmente

Requisitos: .NET 9 SDK y Docker Compose.

```powershell
dotnet test CommercePlatform.sln
docker compose up --build
```

Consultar inventario y pedir el producto de demostracion:

```powershell
Invoke-RestMethod http://localhost:8082/inventory
$body = @{ productId = "11111111-1111-1111-1111-111111111111"; quantity = 2 } | ConvertTo-Json
$order = Invoke-RestMethod -Method Post -Uri http://localhost:8081/orders -ContentType "application/json" -Body $body
Start-Sleep -Seconds 2
Invoke-RestMethod "http://localhost:8081/orders/$($order.id)"
```

El endpoint de creacion responde `202 Accepted`; consultar el pedido de nuevo para observar el resultado asincrono. RabbitMQ Management esta en <http://localhost:15672> (`commerce` / `local-dev-only`), solo para desarrollo.

## Cambiar el broker

`EventBus:Provider` acepta `RabbitMQ`, `Kafka` o `AzureServiceBus`. Las credenciales y endpoints son configuracion externa, no secretos incluidos en el codigo.

Variables para Docker Compose:

| Proveedor | Variables |
|---|---|
| RabbitMQ | `EventBus__Provider=RabbitMQ`, `EventBus__RabbitMqConnectionString=amqp://...` |
| Kafka | `EventBus__Provider=Kafka`, `EventBus__KafkaBootstrapServers=host:9092` |
| Azure Service Bus | `EventBus__Provider=AzureServiceBus`, `EventBus__AzureServiceBusConnectionString=<connection-string>` |

Para Kubernetes, crear un Secret preexistente con solo las claves correspondientes (los nombres `__` son la convencion de configuracion de .NET):

```powershell
kubectl create namespace commerce
kubectl -n commerce create secret generic commerce-broker `
  --from-literal=EventBus__RabbitMqConnectionString='amqp://usuario:clave@rabbitmq:5672'
```

Para cambiar de broker, actualizar `eventBus.provider` en ambos charts y crear la clave de Secret adecuada (`EventBus__KafkaBootstrapServers` o `EventBus__AzureServiceBusConnectionString`). RabbitMQ declara exchanges y colas durables al publicar/consumir. En Azure Service Bus, crear previamente los topics/subscriptions; en Kafka, habilitar la creacion automatica de topics o aprovisionarlos.

## Kubernetes, Helm y Argo CD

Se incluyen dos charts independientes en `charts/orders` y `charts/inventory`, con defaults y overrides, PVC, service, probes, limites de recursos y soporte para un Secret existente. Los charts asumen un broker externo al cluster.

Instalacion manual de ejemplo:

```powershell
helm upgrade --install orders .\charts\orders --namespace commerce --create-namespace
helm upgrade --install inventory .\charts\inventory --namespace commerce
```

Para GitOps:

1. Publicar este repositorio en Git y reemplazar `YOUR_ORG/YOUR_REPOSITORY` y `YOUR_ORG` en `argocd/apps/*.yaml`.
2. Ajustar los repositorios de imagen y los valores del broker/secret para el cluster.
3. Instalar Argo CD en el cluster y registrar el repositorio Git (credenciales por Secret de Argo CD si es privado):

```powershell
kubectl create namespace argocd
kubectl apply -n argocd -f https://raw.githubusercontent.com/argoproj/argo-cd/stable/manifests/install.yaml
```

4. Aplicar las dos Applications:

```powershell
kubectl apply -f .\argocd\apps\orders.yaml
kubectl apply -f .\argocd\apps\inventory.yaml
```

Las Applications sincronizan automaticamente los charts y reconcilian cambios con `selfHeal`. Las imagenes se leen de `charts/*/values.yaml`, que actualiza el pipeline; no fijar `image.repository` dentro de los valores inline de Argo CD porque sobrescribiria el repositorio actualizado por CI. Configurar `imagePullSecrets` si el paquete GHCR no es publico.

## CI/CD por commit

`.github/workflows/ci-cd.yml` se ejecuta en `main` para cambios de codigo. Ejecuta las pruebas, valida los charts, construye y publica ambas imagenes con el SHA del commit y actualiza `charts/*/values.yaml`. Ese commit de GitOps es detectado por Argo CD, que despliega la version publicada.

Dar al `GITHUB_TOKEN` del repositorio permisos de escritura para Packages y Contents; habilitar el workflow y verificar que Argo CD tenga acceso de lectura al repo. Los commits de GitOps de la Action no disparan un nuevo build.

## Grabacion de entrega

El PDF pide codigo fuente y video. Para el video, mostrar el flujo de `POST /orders` hasta el estado final, la reserva en inventario, las dos imagenes/contenedores, los charts y la sincronizacion de Argo CD; explicar tambien el workflow y el punto de configuracion del broker.
