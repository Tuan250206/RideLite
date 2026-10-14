const TRIP_API = "http://localhost:5002/api";
const MATCH_API = "http://localhost:5117/api";

async function createTrip(data) {
  const res = await fetch(`${TRIP_API}/trips`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(data)
  });

  if (!res.ok) {
    const err = await res.text();
    throw new Error(err || "Tạo chuyến thất bại");
  }

  return res.json();
}

async function getTrip(tripId) {
  const res = await fetch(`${TRIP_API}/trips/${tripId}`);
  if (!res.ok) throw new Error("Không lấy được thông tin chuyến");
  return res.json();
}

async function acceptTripForDriver(tripId, driverId) {
  const res = await fetch(
    `${TRIP_API}/trips/${encodeURIComponent(tripId)}/driver-accept`,
    {
      method: "POST",
      headers: { "Content-Type": "application/json" },
      body: JSON.stringify({ driverId })
    }
  );

  if (!res.ok) {
    const err = await res.text();
    throw new Error(err || "Không thể nhận chuyến");
  }

  return res.json();
}

async function getAvailableDrivers() {
  const res = await fetch(`${MATCH_API}/Drivers/available`);
  if (!res.ok) throw new Error("Không lấy được danh sách tài xế");
  return res.json();
}

async function getDriver(driverId) {
  const res = await fetch(
    `${MATCH_API}/Drivers/${encodeURIComponent(driverId)}`
  );

  if (!res.ok) {
    throw new Error("Không lấy được thông tin tài xế");
  }

  return res.json();
}

async function createDriver(data) {
  const res = await fetch(`${MATCH_API}/Drivers`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify(data)
  });

  if (!res.ok) {
    const err = await res.text();
    throw new Error(err || "Thêm tài xế thất bại");
  }

  return res.json();
}

async function rejectDriver(tripId, driverId, pickupLatitude, pickupLongitude) {
  const res = await fetch("http://localhost:5117/test/driver-rejected", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({
      tripId,
      driverId,
      pickupLatitude,
      pickupLongitude
    })
  });

  if (!res.ok) {
    const err = await res.text();
    throw new Error(err || "Từ chối chuyến thất bại");
  }

  return res.json();
}

async function completeTripForDriver(driverId) {
  const res = await fetch("http://localhost:5117/test/trip-completed", {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ driverId })
  });

  if (!res.ok) {
    const err = await res.text();
    throw new Error(err || "Hoàn thành chuyến thất bại");
  }

  return res.json();
}