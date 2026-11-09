const DRIVER_ID_STORAGE_KEY = "swiftRideDriverId";
const driverIdInput = document.getElementById("driverId");
let currentDriverId = localStorage.getItem(DRIVER_ID_STORAGE_KEY) ||
    driverIdInput.value.trim();
let displayedTripId = null;
let displayedTripStatus = null;
let loadingTrips = false;
let performingTripAction = false;

driverIdInput.value = currentDriverId;

async function loadDriverDirectory() {
    try {
        const response = await fetch('http://localhost:5117/api/Drivers/all');
        if (!response.ok) {
            throw new Error(`Không tải được danh sách tài xế (HTTP ${response.status}).`);
        }

        const drivers = await response.json();
        const options = document.createDocumentFragment();
        drivers.forEach(driver => {
            const option = document.createElement('option');
            option.value = driver.driverId;
            option.textContent =
                `${driver.fullName} · ${driver.driverId} · ${driver.isAvailable ? 'Rảnh' : 'Đang bận'}`;
            options.append(option);
        });
        document.getElementById('driverOptions').replaceChildren(options);
    } catch (error) {
        console.error('Lỗi tải danh sách tài xế:', error);
    }
}

function formatFare(fare) {
    return new Intl.NumberFormat('vi-VN', {
        style: 'currency',
        currency: 'VND',
        maximumFractionDigits: 0
    }).format(Number(fare) || 0);
}

function addTripDetail(container, label, value) {
    const row = document.createElement('p');
    const heading = document.createElement('b');
    heading.textContent = `${label}: `;
    row.append(heading, document.createTextNode(value || 'Đang cập nhật...'));
    container.append(row);
}

function getRejectedTripsKey() {
    return `swiftRideRejectedTrips:${currentDriverId}`;
}

function getRejectedTripIds() {
    const key = getRejectedTripsKey();
    const stored = localStorage.getItem(key);
    if (!stored) return new Set();
    return new Set(stored.split(",").filter(Boolean));
}

function saveRejectedTripIds(tripIds) {
    const key = getRejectedTripsKey();
    if (tripIds.size) {
        localStorage.setItem(key, [...tripIds].join(","));
    } else {
        localStorage.removeItem(key);
    }
}

async function loadDriverTrips() {
    if (loadingTrips || performingTripAction) return;

    currentDriverId = driverIdInput.value.trim();
    const tripListContainer = document.getElementById('tripList');

    if (!currentDriverId) {
        tripListContainer.textContent = 'Vui lòng nhập Driver ID.';
        return;
    }

    if (localStorage.getItem(DRIVER_ID_STORAGE_KEY) !== currentDriverId) {
        localStorage.setItem(DRIVER_ID_STORAGE_KEY, currentDriverId);
    }

    loadingTrips = true;
    try {
        const response = await fetch(
            `http://localhost:5002/api/trips/driver/${encodeURIComponent(currentDriverId)}/active`
        );
        if (!response.ok) {
            throw new Error(`Không tải được chuyến (HTTP ${response.status}).`);
        }

        const assignedTrips = await response.json();
        if (!Array.isArray(assignedTrips)) {
            throw new Error('TripService trả về danh sách chuyến không hợp lệ.');
        }
        const rejectedTripIds = getRejectedTripIds();
        const assignedTripIds = new Set(assignedTrips.map(trip => trip.tripId));
        for (const rejectedTripId of rejectedTripIds) {
            if (!assignedTripIds.has(rejectedTripId)) {
                rejectedTripIds.delete(rejectedTripId);
            }
        }
        saveRejectedTripIds(rejectedTripIds);
        const trips = assignedTrips.filter(trip => !rejectedTripIds.has(trip.tripId));
        tripListContainer.replaceChildren();

        if (!trips.length) {
            tripListContainer.textContent = assignedTrips.length
                ? 'Đã từ chối lời mời. Đang chờ hệ thống ghép tài xế tiếp theo...'
                : 'Chưa có chuyến nào được ghép với Driver ID này.';
            document.getElementById('activeTripContainer').style.display = 'none';
            document.getElementById('availableTripsSection').style.display = 'block';
            displayedTripId = null;
            displayedTripStatus = null;
            return;
        }

        trips.forEach(trip => {
            const card = document.createElement('div');
            card.className = 'trip-card';
            const details = document.createElement('div');
            details.className = 'trip-details';
            addTripDetail(details, 'Mã chuyến', trip.tripId);
            addTripDetail(details, 'Điểm đón', trip.pickupAddress);
            addTripDetail(details, 'Điểm trả', trip.dropoffAddress);
            addTripDetail(details, 'Trạng thái', trip.status);
            addTripDetail(details, 'Giá chuyến đi', formatFare(trip.finalFare));

            const button = document.createElement('button');
            button.className = 'btn accept-btn';
            button.textContent = trip.status === 'Requested' ? 'Xem lời mời' : 'Xem chuyến';
            button.addEventListener('click', () => {
                showActiveTripSection(trip);
            });
            card.append(details, button);
            tripListContainer.append(card);
        });

        const selectedTrip = trips.find(trip => trip.tripId === displayedTripId) || trips[0];
        showActiveTripSection(selectedTrip);
    } catch (error) {
        console.error('Lỗi tải chuyến tài xế:', error);
        tripListContainer.textContent = `Không tải được chuyến: ${error.message}`;
    } finally {
        loadingTrips = false;
    }
}

function showActiveTripSection(trip) {
    document.getElementById('availableTripsSection').style.display = 'block';
    document.getElementById('activeTripContainer').style.display = 'block';
    const details = document.getElementById('activeTripDetails');
    details.replaceChildren();
    addTripDetail(details, 'Mã chuyến', trip.tripId);
    addTripDetail(details, 'Điểm đón', trip.pickupAddress);
    addTripDetail(details, 'Điểm trả', trip.dropoffAddress);
    addTripDetail(details, 'Trạng thái', trip.status);
    addTripDetail(details, 'Giá chuyến đi', formatFare(trip.finalFare));

    const acceptButton = document.getElementById('btnAccept');
    const rejectButton = document.getElementById('btnReject');
    const cancelButton = document.getElementById('btnCancelTrip');
    document.getElementById('btnPickup').disabled = trip.status !== 'Accepted';
    document.getElementById('btnComplete').disabled = trip.status !== 'PickedUp';
    cancelButton.style.display =
        trip.status === 'Accepted' || trip.status === 'PickedUp' ? '' : 'none';
    cancelButton.disabled = false;
    cancelButton.onclick = () => cancelActiveTrip(trip.tripId);
    acceptButton.style.display = trip.status === 'Requested' ? '' : 'none';
    acceptButton.disabled = trip.status !== 'Requested';
    acceptButton.onclick = () => acceptDriverTrip(trip.tripId);
    rejectButton.style.display = trip.status === 'Requested' ? '' : 'none';
    rejectButton.disabled = trip.status !== 'Requested';
    rejectButton.onclick = () => rejectDriverTrip(trip);
    document.getElementById('btnPickup').onclick = () => pickupTrip(trip.tripId);
    document.getElementById('btnComplete').onclick = () => completeTrip(trip.tripId);

    if (displayedTripId !== trip.tripId || displayedTripStatus !== trip.status) {
        displayedTripId = trip.tripId;
        displayedTripStatus = trip.status;
        renderTripMap('driverTripMap', trip).catch(error => {
            console.error('Lỗi hiển thị bản đồ chuyến:', error);
            addTripDetail(details, 'Bản đồ', error.message);
        });
    }
}

async function acceptDriverTrip(tripId) {
    if (performingTripAction) return;
    performingTripAction = true;
    document.getElementById('btnAccept').disabled = true;
    document.getElementById('btnReject').disabled = true;
    try {
        const response = await fetch(
            `http://localhost:5002/api/trips/${encodeURIComponent(tripId)}/driver-accept`,
            {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ driverId: currentDriverId })
            }
        );
        if (!response.ok) {
            throw new Error(await response.text() || `Không thể nhận chuyến (HTTP ${response.status}).`);
        }

        await loadDriverTrips();
    } catch (error) {
        console.error('Lỗi khi nhận chuyến:', error);
        alert(`Không thể nhận chuyến: ${error.message}`);
    } finally {
        performingTripAction = false;
        loadDriverTrips();
    }
}

async function rejectDriverTrip(trip) {
    if (performingTripAction) return;
    performingTripAction = true;
    document.getElementById('btnAccept').disabled = true;
    document.getElementById('btnReject').disabled = true;
    try {
        const vehicleType = typeof trip.vehicleType === 'number'
            ? trip.vehicleType
            : { Bike: 1, Car4: 2, Car7: 3 }[trip.vehicleType];
        if (![1, 2, 3].includes(vehicleType)) {
            throw new Error('Chuyến đi thiếu loại xe hợp lệ; không thể tìm tài xế thay thế an toàn.');
        }

        const response = await fetch('http://localhost:5117/api/Drivers/reject', {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({
                tripId: trip.tripId,
                driverId: currentDriverId,
                pickupLatitude: Number(trip.pickupLat),
                pickupLongitude: Number(trip.pickupLng),
                vehicleType
            })
        });
        if (!response.ok) {
            throw new Error(await response.text() || `Không thể từ chối chuyến (HTTP ${response.status}).`);
        }

        const rejectedTripIds = getRejectedTripIds();
        rejectedTripIds.add(trip.tripId);
        saveRejectedTripIds(rejectedTripIds);
        document.getElementById('activeTripContainer').style.display = 'none';
        document.getElementById('tripList').textContent =
            'Đã từ chối lời mời. Đang tìm tài xế tiếp theo...';
    } catch (error) {
        console.error('Lỗi khi từ chối chuyến:', error);
        alert(`Không thể từ chối chuyến: ${error.message}`);
    } finally {
        performingTripAction = false;
        loadDriverTrips();
    }
}

async function cancelActiveTrip(tripId) {
    if (performingTripAction) return;
    if (!confirm('Bạn có chắc muốn hủy chuyến này không?')) return;

    performingTripAction = true;
    const cancelButton = document.getElementById('btnCancelTrip');
    cancelButton.disabled = true;
    try {
        const response = await fetch(
            `http://localhost:5002/api/trips/${encodeURIComponent(tripId)}/driver-cancel`,
            {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ driverId: currentDriverId })
            }
        );
        if (!response.ok) {
            throw new Error(await response.text() || `Không thể hủy chuyến (HTTP ${response.status}).`);
        }

        await loadDriverTrips();
    } catch (error) {
        console.error('Lỗi khi hủy chuyến:', error);
        alert(`Không thể hủy chuyến: ${error.message}`);
    } finally {
        performingTripAction = false;
        cancelButton.disabled = false;
        loadDriverTrips();
    }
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
            loadDriverTrips();
        } else {
            alert(await response.text() || "Không thể thực hiện đón khách!");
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
            loadDriverTrips();
        } else {
            alert(await response.text() || "Không thể hoàn thành chuyến đi!");
        }
    } catch (error) {
        console.error('Lỗi khi hoàn thành chuyến:', error);
    }
}

document.getElementById('loadDriverTrips').addEventListener('click', loadDriverTrips);
driverIdInput.addEventListener('keydown', event => {
    if (event.key === 'Enter') loadDriverTrips();
});
window.addEventListener('storage', event => {
    if (event.key !== DRIVER_ID_STORAGE_KEY || !event.newValue) return;
    driverIdInput.value = event.newValue;
    loadDriverTrips();
});

loadDriverTrips();
setInterval(loadDriverTrips, 3000);
loadDriverDirectory();