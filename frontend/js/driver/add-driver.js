async function submitDriver() {
  const status = document.getElementById("status");
  status.textContent = "Đang gửi...";
  status.className = "status loading";

  const data = {
    driverId: document.getElementById("driverId").value.trim(),
    fullName: document.getElementById("fullName").value.trim(),
    phone: document.getElementById("phone").value.trim(),
    vehicleType: document.getElementById("vehicleType").value.trim() || "Car",
    licensePlate: document.getElementById("licensePlate").value.trim(),
    isAvailable: true,
    location: {
      type: "Point",
      coordinates: [
        parseFloat(document.getElementById("lng").value),
        parseFloat(document.getElementById("lat").value)
      ]
    },
    rating: parseFloat(document.getElementById("rating").value) || 5
  };

  try {
    await createDriver(data);
    status.textContent = "Thêm tài xế thành công!";
    status.className = "status success";
  } catch (error) {
    status.textContent = "Lỗi: " + error.message;
    status.className = "status error";
  }
}

document.getElementById("addDriverButton")
  .addEventListener("click", submitDriver);
