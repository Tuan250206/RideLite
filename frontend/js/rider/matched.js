// 1. Khởi tạo bản đồ tập trung tại TP.HCM
const map = L.map('map').setView([10.7769, 106.7009], 13);

L.tileLayer('https://{s}.tile.openstreetmap.org/{z}/{x}/{y}.png', {
    maxZoom: 19,
    attribution: '&copy; OpenStreetMap contributors'
}).addTo(map);

// 2. Lấy TripId từ URL hoặc dùng ID mặc định để test
const urlParams = new URLSearchParams(window.location.search);
const tripId = urlParams.get('tripId') || "4e872c53-13a3-473e-942d-f7b0ea14c32f"; 

let driverMarker = null;

// 3. Gọi API lấy thông tin chuyến đi từ Backend TripService (Cổng 5002)
const apiUrl = `http://localhost:5002/api/trips/${tripId}`;

fetch(apiUrl)
    .then(response => {
        if (!response.ok) {
            throw new Error('Không thể lấy thông tin chuyến đi từ server.');
        }
        return response.json();
    })
    .then(tripData => {
        document.getElementById('tripInfo').innerHTML = `
            <b>Mã chuyến đi:</b> ${tripData.tripId} <br>
            <b>Mã tài xế:</b> ${tripData.driverId || 'Đang cập nhật...'} <br>
            <b>Điểm đón:</b> ${tripData.pickupAddress} <br>
            <b>Điểm trả:</b> ${tripData.dropoffAddress} <br>
            <b>Trạng thái:</b> <span style="color: green; font-weight: bold;">${tripData.status}</span>
        `;

        const pickupLat = tripData.pickupLat || 10.785000;
        const pickupLng = tripData.pickupLng || 106.685000;
        const dropoffLat = tripData.dropoffLat || 10.772118;
        const dropoffLng = tripData.dropoffLng || 106.698263;

        // Đặt Marker Điểm đón & Điểm trả
        L.marker([pickupLat, pickupLng]).addTo(map)
            .bindPopup('<b>Điểm đón (Pickup)</b>');

        L.marker([dropoffLat, dropoffLng]).addTo(map)
            .bindPopup('<b>Điểm đến (Dropoff)</b>');

        // Khởi tạo vị trí ban đầu của tài xế (lệch một chút so với điểm đón)
        const initialDriverLat = pickupLat + 0.003; 
        const initialDriverLng = pickupLng - 0.003;

        // 👉 Tạo icon hình chiếc xe cho tài xế
        const carIcon = L.divIcon({
            className: 'custom-car-icon',
            html: '<div style="font-size: 22px; background: white; border-radius: 50%; width: 36px; height: 36px; display: flex; align-items: center; justify-content: center; box-shadow: 0 3px 6px rgba(0,0,0,0.3);">🚗</div>',
            iconSize: [36, 36],
            iconAnchor: [18, 18]
        });

        // 👉 Gắn icon xe vào marker
        driverMarker = L.marker([initialDriverLat, initialDriverLng], { icon: carIcon })
            .addTo(map)
            .bindPopup('<b>Tài xế của bạn đang đến</b>')
            .openPopup();

        // 4. Gọi OSRM API vẽ đường đi
        const osrmUrl = `https://router.project-osrm.org/route/v1/driving/${pickupLng},${pickupLat};${dropoffLng},${dropoffLat}?overview=full&geometries=geojson`;

        return fetch(osrmUrl)
            .then(res => res.json())
            .then(osrmData => {
                if (osrmData.routes && osrmData.routes.length > 0) {
                    const route = osrmData.routes[0];
                    const coordinates = route.geometry.coordinates.map(coord => [coord[1], coord[0]]);

                    L.polyline(coordinates, {
                        color: '#3498db',
                        weight: 6,
                        opacity: 0.8
                    }).addTo(map);
                }

                // 📌 Đưa cả điểm đón, điểm trả và tài xế vào chung một khung nhìn bản đồ
                const bounds = L.latLngBounds([
                    [pickupLat, pickupLng],
                    [dropoffLat, dropoffLng],
                    [initialDriverLat, initialDriverLng]
                ]);
                map.fitBounds(bounds, { padding: [50, 50] });

                // Sau 2 giây, cho tài xế bắt đầu di chuyển về điểm đón
                setTimeout(() => {
                    simulateDriverMovement(pickupLat, pickupLng);
                }, 2000);
            });
    })
    .catch(error => {
        console.error('Lỗi:', error);
        document.getElementById('tripInfo').innerHTML = `<span style="color: red;">Lỗi tải dữ liệu chuyến đi! Hãy kiểm tra lại Backend.</span>`;
    });

// Hàm giả lập tài xế di chuyển từng bước trên bản đồ
function simulateDriverMovement(targetLat, targetLng) {
    if (!driverMarker) return;

    let currentLat = driverMarker.getLatLng().lat;
    let currentLng = driverMarker.getLatLng().lng;

    const step = 0.0004; 
    
    const interval = setInterval(() => {
        if (Math.abs(currentLat - targetLat) < 0.0001 && Math.abs(currentLng - targetLng) < 0.0001) {
            clearInterval(interval);
            driverMarker.bindPopup('<b>🚗 Tài xế đã đến điểm đón!</b>').openPopup();
            return;
        }

        if (currentLat < targetLat) currentLat += step;
        if (currentLat > targetLat) currentLat -= step;
        if (currentLng < targetLng) currentLng += step;
        if (currentLng > targetLng) currentLng -= step;

        driverMarker.setLatLng([currentLat, currentLng]);
    }, 1000);
}

// 👉 THÊM LOGIC XỬ LÝ NÚT HỦY CHUYẾN
document.getElementById('cancelTripBtn').addEventListener('click', () => {
    if (confirm("Bạn có chắc chắn muốn hủy chuyến đi này không?")) {
        // Gọi API hủy chuyến xuống Backend TripService (Port 5002)
        // (Tùy theo endpoint Backend của bạn, thường là PUT hoặc POST /api/trips/{tripId}/cancel)
        fetch(`http://localhost:5002/api/trips/${tripId}/cancel`, {
            method: 'POST', // Hoặc PUT tùy thiết kế API của bạn
            headers: {
                'Content-Type': 'application/json'
            }
        })
        .then(response => {
            if (response.ok) {
                alert("Đã hủy chuyến đi thành công!");
                // Chuyển hướng về trang chủ hoặc trang đặt xe
                window.location.href = 'index.html'; 
            } else {
                alert("Không thể hủy chuyến đi lúc này. Vui lòng thử lại!");
            }
        })
        .catch(error => {
            console.error('Lỗi khi hủy chuyến:', error);
            alert("Lỗi kết nối đến server!");
        });
    }
});