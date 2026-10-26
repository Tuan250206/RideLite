const currentDriverId = "seed-q7-car7";

// 1. Tải danh sách các cuốc xe đang chờ (Status = Requested)
function loadAvailableTrips() {
    fetch('http://localhost:5002/api/trips/searching')
        .then(response => {
            if (!response.ok) throw new Error('Không thể tải danh sách cuốc xe.');
            return response.json();
        })
        .then(trips => {
            const tripListContainer = document.getElementById('tripList');
            
            if (!trips || trips.length === 0) {
                tripListContainer.innerHTML = '<p>Hiện tại không có cuốc xe nào đang chờ tài xế.</p>';
                return;
            }

            let htmlContent = '';
            trips.forEach(trip => {
                htmlContent += `
                    <div class="trip-card">
                        <div class="trip-details">
                            <p><b>Mã chuyến:</b> ${trip.tripId}</p>
                            <p><b>Điểm đón:</b> ${trip.pickupAddress}</p>
                            <p><b>Điểm trả:</b> ${trip.dropoffAddress}</p>
                        </div>
                        <button class="btn accept-btn" onclick="acceptTrip('${trip.tripId}')">Nhận chuyến</button>
                    </div>
                `;
            });
            tripListContainer.innerHTML = htmlContent;
        })
        .catch(error => {
            console.error('Lỗi:', error);
            document.getElementById('tripList').innerHTML = '<p style="color: #e74c3c;">Hiện không có cuốc xe nào đang chờ hoặc lỗi kết nối server.</p>';
        });
}

// 2. Tài xế bấm "Nhận chuyến"
function acceptTrip(tripId) {
    fetch(`http://localhost:5002/api/trips/${tripId}/driver-accept`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ driverId: currentDriverId })
    })
    .then(response => {
        if (response.ok) {
            alert("Nhận chuyến thành công!");
            currentActiveTripId = tripId;
            showActiveTripSection(tripId);
        } else {
            return response.json().then(err => { alert(err.message || "Lỗi khi nhận chuyến!"); });
        }
    })
    .catch(error => {
        console.error('Lỗi khi nhận chuyến:', error);
        alert("Lỗi kết nối đến server backend!");
    });
}

// 3. Hiển thị khung chuyến đi đang thực hiện
function showActiveTripSection(tripId) {
    document.getElementById('availableTripsSection').style.display = 'none';
    document.getElementById('activeTripContainer').style.display = 'block';
    document.getElementById('activeTripDetails').innerHTML = `
        <p><b>Mã chuyến:</b> ${tripId}</p>
        <p><b>Trạng thái:</b> <span style="color: #27ae60; font-weight: bold;">Đã nhận chuyến (Accepted)</span></p>
    `;

    // Gán sự kiện cho các nút
    document.getElementById('btnPickup').onclick = () => pickupTrip(tripId);
    document.getElementById('btnComplete').onclick = () => completeTrip(tripId);
}

// 4. Gọi API Đón khách (Pickup)
async function pickupTrip(tripId) {
    try {
        const response = await fetch(`http://localhost:5002/api/trips/${tripId}/pickup`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ driverId: currentDriverId })
        });
        if (response.ok) {
            alert("Đã đón khách thành công!");
            document.getElementById('activeTripDetails').innerHTML = `
                <p><b>Mã chuyến:</b> ${tripId}</p>
                <p><b>Trạng thái:</b> <span style="color: #2980b9; font-weight: bold;">Đã đón khách - Đang di chuyển (PickedUp)</span></p>
            `;
        } else {
            alert("Không thể thực hiện đón khách!");
        }
    } catch (error) {
        console.error('Lỗi khi đón khách:', error);
    }
}

// 5. Gọi API Hoàn thành chuyến (Complete)
async function completeTrip(tripId) {
    try {
        const response = await fetch(`http://localhost:5002/api/trips/${tripId}/complete`, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ rating: 5 })
        });
        if (response.ok) {
            alert("Chuyến đi đã hoàn thành xuất sắc!");
            // Quay lại danh sách chờ
            document.getElementById('activeTripContainer').style.display = 'none';
            document.getElementById('availableTripsSection').style.display = 'block';
            loadAvailableTrips();
        } else {
            alert("Không thể hoàn thành chuyến đi!");
        }
    } catch (error) {
        console.error('Lỗi khi hoàn thành chuyến:', error);
    }
}

// Tự động tải danh sách khi mở trang
loadAvailableTrips();