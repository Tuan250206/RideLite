# SwiftRide

SwiftRide là project demo microservices dùng .NET, RabbitMQ, MongoDB, PostgreSQL và OpenTelemetry. Frontend hiện có là **Notification Center**: giao diện xem lịch sử thông báo và nhận toast realtime; chưa phải ứng dụng gọi xe đầy đủ cho hành khách/tài xế.

## Yêu cầu

- Docker Desktop đang chạy, có Docker Compose.
- Git clone/copy toàn bộ repository về máy.
- Trình duyệt hiện đại.
- Nếu chạy ứng dụng trực tiếp bằng .NET thay vì Docker: cài .NET SDK 8 và .NET SDK 10.

## Chạy toàn bộ hệ thống bằng Docker Compose (khuyến nghị)

Mở PowerShell tại thư mục chứa `docker-compose.yml`:

```powershell
docker compose up --build -d
```

Lần chạy đầu, Docker cần tải các image và build service nên có thể mất vài phút. Xem trạng thái:

```powershell
docker compose ps
```

Các container nền tảng sẽ hiện `healthy` sau khi khởi động. Theo dõi log:

```powershell
docker compose logs -f notification-service
```

Mở ứng dụng:

| Thành phần | URL |
| --- | --- |
| Notification Center (frontend + Notification API) | <http://localhost:5206> |
| Trip Service Swagger | <http://localhost:5201/swagger> |
| Matching Service Swagger | <http://localhost:5202/swagger> |
| Payment Service health | <http://localhost:5203/health/live> |
| RabbitMQ Management | <http://localhost:15672> |
| Prometheus | <http://localhost:9090> |
| Grafana dashboard | <http://localhost:3001/d/swiftride-observability/swiftride-observability> |
| Jaeger traces | <http://localhost:16686> |

RabbitMQ Management dùng tài khoản demo mặc định `swiftride` / `change-this-local-password`. Có thể đặt `RABBITMQ_USER` và `RABBITMQ_PASSWORD` trong file `.env` ở thư mục gốc **trước lần khởi động đầu tiên**. Đây là thông tin demo local, không dùng các giá trị mặc định khi triển khai môi trường thật.

### Dừng và chạy lại

```powershell
# Dừng container, giữ lại dữ liệu trong các named volume
docker compose down

# Chạy lại
docker compose up -d
```

Không dùng `docker compose down -v` nếu muốn giữ dữ liệu MongoDB, PostgreSQL, RabbitMQ, Prometheus và Grafana.

## Dùng Notification Center

1. Mở <http://localhost:5206>.
2. Chọn **Hành khách**, nhập Rider ID, ví dụ `rider-001`, rồi bấm **Kết nối**. Để nhận thông báo chuyến mới với vai trò **Tài xế**, chọn vai trò tài xế và kết nối.
3. Lịch sử thông báo, trạng thái đã đọc và toast realtime được hiển thị trong trang.
4. Nút **Monitoring** mở Grafana dashboard.

Để thử luồng thông báo khi chưa có tài xế khả dụng, gửi một chuyến đi mới từ PowerShell:

```powershell
$trip = Invoke-RestMethod -Method Post `
  -Uri "http://localhost:5201/api/trips?riderId=rider-001&pickup=Airport&dropoff=District%201"
$trip
```

Matching Service sẽ phát kết quả ghép chuyến; Notification Center của Rider ID `rider-001` nhận thông báo và thêm vào lịch sử. Có thể gọi lại lịch sử và đánh dấu một thông báo đã đọc bằng API:

```powershell
Invoke-RestMethod "http://localhost:5206/api/notifications/rider-001"

$notificationId = "<notification-id>"
Invoke-WebRequest -Method Patch `
  -Uri "http://localhost:5206/api/notifications/rider-001/$notificationId/read"
```

API đánh dấu đã đọc trả `204 No Content` khi thành công. Notification Hub SignalR nằm tại `http://localhost:5206/notifications`.

> UI hiện dùng SignalR JavaScript client từ jsDelivr CDN; cần có Internet để tải thư viện client. Các file UI còn lại được phục vụ trực tiếp bởi Notification Service.

## Chạy Notification Service từ source để phát triển UI/backend

Trước tiên khởi động các dependency cần cho Notification:

```powershell
docker compose up -d rabbitmq trip-mongodb jaeger otel-collector
```

Mở PowerShell tại repository root và chạy:

```powershell
$env:ASPNETCORE_URLS = "http://localhost:5206"
$env:ConnectionStrings__MongoDb = "mongodb://localhost:27017"
$env:MongoDB__Database = "SwiftRideNotifications"
$env:RabbitMQ__Host = "localhost"
$env:RabbitMQ__Port = "5672"
$env:RabbitMQ__Username = "swiftride"
$env:RabbitMQ__Password = "change-this-local-password"
$env:OTEL_SERVICE_NAME = "notification-service"
$env:OTEL_EXPORTER_OTLP_ENDPOINT = "http://localhost:4317"
dotnet run --project src\Notification\NotificationService.csproj
```

Sau đó mở <http://localhost:5206>. Để UI nhận event từ Trip/Matching trong chế độ chạy source, cần khởi động thêm hai service đó; cách nhanh nhất là chạy toàn bộ stack bằng Compose ở trên. Khi dùng thông tin RabbitMQ tùy chỉnh trong `.env`, đặt các biến môi trường tương ứng cho service chạy trực tiếp.

## Kiểm tra nhanh

```powershell
dotnet build SwiftRide.sln
docker compose config --quiet
```

Health endpoints:

- Trip: <http://localhost:5201/health/live>
- Matching: <http://localhost:5202/health/live>
- Payment: <http://localhost:5203/health/live>
- Notification liveness: <http://localhost:5206/health/live>
- Notification readiness (MongoDB + RabbitMQ): <http://localhost:5206/health/ready>

## Giới hạn của demo

- Frontend hiện tập trung vào thông báo, lịch sử, trạng thái đã đọc và kết nối realtime; chưa có luồng đăng nhập thật, bản đồ/GPS tài xế hoặc giao diện đặt xe hoàn chỉnh.
- Payment Service hiện là scaffold; health endpoint không đồng nghĩa với việc nghiệp vụ thanh toán đã được triển khai.
- Các cổng trên được bind vào loopback để dùng local. Không mở stack demo ra Internet nếu chưa bổ sung xác thực, phân quyền và cấu hình secret an toàn.

## Còn thiếu
Dashboard chưa có đủ các chỉ số trong PDF như tỷ lệ đặt chuyến thành công, thời gian matching và tỷ lệ thanh toán lỗi. Dashboard hiện tại ở swiftride.json.

Chống xử lý trùng: lịch sử thông báo có chống tạo bản ghi trùng theo message ID, nhưng event lặp vẫn có thể phát toast SignalR lần nữa. Đây là điểm chưa đáp ứng trọn yêu cầu consumer idempotent trong PDF.

Kiểm tra lỗi và dead-letter: đã cấu hình retry và MassTransit chuyển message lỗi sang error queue; chưa diễn tập tình huống message lỗi nhiều lần hoặc có công cụ theo dõi/phát lại các message đó.

Correlation xuyên luồng: đã có trace và correlation trong luồng Notification, nhưng chưa kiểm thử đầy đủ rằng một mã tương quan xuyên suốt từ API qua RabbitMQ đến mọi service.

Dự tính thêm map để xem vị trí tài xế và người book trip
