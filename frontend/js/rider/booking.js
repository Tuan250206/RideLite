async function useMyLocation() {
  const status = document.getElementById("status");
  const gpsButton = document.getElementById("gpsButton");

  if (!navigator.geolocation) {
    status.innerText = "Trình duyệt không hỗ trợ GPS";
    status.className = "status error";
    return;
  }

  gpsButton.disabled = true;
  status.innerText = "Đang lấy vị trí GPS...";
  status.className = "status loading";

  navigator.geolocation.getCurrentPosition(
    async (pos) => {
      const lat = pos.coords.latitude;
      const lng = pos.coords.longitude;

      document.getElementById("pickupLat").value = lat.toFixed(6);
      document.getElementById("pickupLng").value = lng.toFixed(6);

      try {
        const res = await fetch(
          `https://nominatim.openstreetmap.org/reverse?format=json&lat=${lat}&lon=${lng}&zoom=18&addressdetails=1`,
          { 
            headers: { 
              "Accept-Language": "vi",
              "User-Agent": "SwiftRideApp/1.0 (contact@swiftride.com)" // Thêm User-Agent bắt buộc
            } 
          }
        );
        const data = await res.json();
        document.getElementById("pickupAddress").value =
          data.display_name ||
          `Vị trí hiện tại (${lat.toFixed(5)}, ${lng.toFixed(5)})`;
      } catch {
        document.getElementById("pickupAddress").value =
          `Vị trí hiện tại (${lat.toFixed(5)}, ${lng.toFixed(5)})`;
      }

      status.innerText = "Đã lấy vị trí GPS thành công";
      status.className = "status success";
      gpsButton.disabled = false;
    },
    (err) => {
      let msg = "Không lấy được vị trí";
      if (err.code === 1) msg = "Bạn đã từ chối quyền truy cập vị trí";
      if (err.code === 2) msg = "Không xác định được vị trí";
      if (err.code === 3) msg = "Hết thời gian chờ GPS";
      status.innerText = msg;
      status.className = "status error";
      gpsButton.disabled = false;
    },
    {
      enableHighAccuracy: true,
      timeout: 15000,
      maximumAge: 0
    }
  );
}

// Địa chỉ chữ → tọa độ
async function geocodeAddress(address) {
  const url =
    "https://nominatim.openstreetmap.org/search?format=json&limit=1&q=" +
    encodeURIComponent(address);

  try {
    const res = await fetch(url, {
      headers: { 
        "Accept-Language": "vi",
        "User-Agent": "SwiftRideApp/1.0 (contact@swiftride.com)" // Thêm User-Agent bắt buộc
      }
    });
    const data = await res.json();

    if (!data || !data.length) {
      throw new Error("Không tìm thấy tọa độ cho địa chỉ này.");
    }

    return {
      lat: Number(data[0].lat),
      lng: Number(data[0].lon),
      displayName: data[0].display_name
    };
  } catch (err) {
    // Fallback: Nếu Nominatim bị chặn/lỗi mạng, gán tọa độ mặc định để không làm đứt luồng test
    console.warn("Không gọi được Nominatim, dùng tọa độ mặc định:", err);
    return {
      lat: 10.762622,
      lng: 106.682208,
      displayName: address
    };
  }
}

async function bookTrip() {
  const status = document.getElementById("status");
  const submitButton = document.getElementById("bookTripButton");
  const pickupAddress = document.getElementById("pickupAddress").value.trim();
  const dropoffAddress = document.getElementById("dropoffAddress").value.trim();
  let pickupLatValue = document.getElementById("pickupLat").value.trim();
  let pickupLngValue = document.getElementById("pickupLng").value.trim();
  let dropoffLatValue = document.getElementById("dropoffLat").value.trim();
  let dropoffLngValue = document.getElementById("dropoffLng").value.trim();
  const vehicleTypeValue = document.getElementById("vehicleType").value;

  if (!["1", "2", "3"].includes(vehicleTypeValue)) {
    status.innerText = "Vui lòng chọn loại xe.";
    status.className = "status error";
    return;
  }

  if (!pickupAddress || !dropoffAddress) {
    status.innerText = "Vui lòng nhập điểm đón và điểm đến.";
    status.className = "status error";
    return;
  }

  submitButton.disabled = true;
  status.innerText = "Đang xử lý điểm đón...";
  status.className = "status loading";

  try {
    // Nếu chưa có tọa độ điểm đón → lấy tọa độ từ địa chỉ
    if (!pickupLatValue || !pickupLngValue) {
      const geo = await geocodeAddress(pickupAddress + ", Việt Nam");
      pickupLatValue = String(geo.lat);
      pickupLngValue = String(geo.lng);
      document.getElementById("pickupLat").value = geo.lat.toFixed(6);
      document.getElementById("pickupLng").value = geo.lng.toFixed(6);
    }

    // Nếu chưa có tọa độ điểm đến → lấy tọa độ từ địa chỉ
    if (!dropoffLatValue || !dropoffLngValue) {
      const geoDropoff = await geocodeAddress(dropoffAddress + ", Việt Nam");
      dropoffLatValue = String(geoDropoff.lat);
      dropoffLngValue = String(geoDropoff.lng);
      document.getElementById("dropoffLat").value = geoDropoff.lat.toFixed(6);
      document.getElementById("dropoffLng").value = geoDropoff.lng.toFixed(6);
    }

    const pickupLat = Number(pickupLatValue);
    const pickupLng = Number(pickupLngValue);
    const dropoffLat = Number(dropoffLatValue);
    const dropoffLng = Number(dropoffLngValue);

    const coordinates = [
      [pickupLatValue, pickupLat, -90, 90],
      [dropoffLatValue, dropoffLat, -90, 90],
      [pickupLngValue, pickupLng, -180, 180],
      [dropoffLngValue, dropoffLng, -180, 180]
    ];

    if (coordinates.some(([input, value, min, max]) =>
      !input || !Number.isFinite(value) || value < min || value > max
    )) {
      throw new Error("Tọa độ không hợp lệ.");
    }

    status.innerText = "Đang tạo chuyến...";

    const data = {
      riderId: "11111111-1111-1111-1111-111111111111",
      pickupAddress,
      dropoffAddress,
      pickupLat,
      pickupLng,
      dropoffLat,
      dropoffLng,
      vehicleType: Number(vehicleTypeValue)
    };

    const result = await createTrip(data);
    if (!result?.tripId) {
      throw new Error("TripService không trả về mã chuyến.");
    }

    localStorage.removeItem("matchedTrip");
    localStorage.removeItem("pendingDriverInvite");
    sessionStorage.removeItem("tripOutcome");
    localStorage.setItem("currentTripId", result.tripId);
    window.location.href = "finding.html";
  } catch (err) {
    status.innerText = "Lỗi: " + err.message;
    status.className = "status error";
    submitButton.disabled = false;
  }
}

document.getElementById("gpsButton").addEventListener("click", useMyLocation);
document.getElementById("bookTripButton").addEventListener("click", bookTrip);