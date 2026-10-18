async function showMatchedTrip() {
  const trip = JSON.parse(localStorage.getItem("matchedTrip") || "{}");
  const status = document.getElementById("driverInfoStatus");

  document.getElementById("tripId").textContent = trip.tripId || "—";

  if (!trip.driverId) {
    document.getElementById("driverName").textContent = "Chưa có thông tin";
    document.getElementById("licensePlate").textContent = "Chưa có thông tin";
    document.getElementById("vehicleType").textContent =
      trip.vehicleType || "Chưa có thông tin";
    status.textContent = "Không tìm thấy mã tài xế trong thông tin chuyến đi.";
    return;
  }

  try {
    const driver = await getDriver(trip.driverId);
    document.getElementById("driverName").textContent =
      driver.fullName || "Chưa có thông tin";
    document.getElementById("licensePlate").textContent =
      driver.licensePlate || "Chưa có thông tin";
    document.getElementById("vehicleType").textContent =
      driver.vehicleType || trip.vehicleType || "Chưa có thông tin";
    status.textContent = "";
  } catch (error) {
    console.error("Lỗi tải thông tin tài xế:", error);
    document.getElementById("driverName").textContent = trip.driverId;
    document.getElementById("licensePlate").textContent = "Chưa có thông tin";
    document.getElementById("vehicleType").textContent =
      trip.vehicleType || "Chưa có thông tin";
    status.textContent = "Đã ghép tài xế nhưng tải thông tin chi tiết thất bại.";
  }
}

showMatchedTrip();
