async function bookTrip() {
  const status = document.getElementById("status");
  const submitButton = document.getElementById("bookTripButton");
  const pickupAddress = document.getElementById("pickupAddress").value.trim();
  const dropoffAddress = document.getElementById("dropoffAddress").value.trim();
  const pickupLatValue = document.getElementById("pickupLat").value.trim();
  const pickupLngValue = document.getElementById("pickupLng").value.trim();
  const dropoffLatValue = document.getElementById("dropoffLat").value.trim();
  const dropoffLngValue = document.getElementById("dropoffLng").value.trim();
  const pickupLat = Number(pickupLatValue);
  const pickupLng = Number(pickupLngValue);
  const dropoffLat = Number(dropoffLatValue);
  const dropoffLng = Number(dropoffLngValue);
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

  const coordinates = [
    [pickupLatValue, pickupLat, -90, 90],
    [dropoffLatValue, dropoffLat, -90, 90],
    [pickupLngValue, pickupLng, -180, 180],
    [dropoffLngValue, dropoffLng, -180, 180]
  ];

  if (coordinates.some(([input, value, min, max]) =>
    !input || !Number.isFinite(value) || value < min || value > max
  )) {
    status.innerText = "Tọa độ không hợp lệ. Vui lòng kiểm tra vĩ độ và kinh độ.";
    status.className = "status error";
    return;
  }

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

  submitButton.disabled = true;
  status.innerText = "Đang tạo chuyến...";
  status.className = "status loading";

  try {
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