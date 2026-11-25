const TRIP_API = "http://localhost:5002/api";
const MATCH_API = "http://localhost:5117/api";
const PAYMENT_API = "http://localhost:5187/api";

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

async function cancelTrip(tripId, driverId = null) {
  const res = await fetch(`${TRIP_API}/trips/${encodeURIComponent(tripId)}/cancel`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({ driverId }) // Truyền kèm driverId nếu đã có tài xế nhận chuyến, để MatchingService biết đường trả xe về rảnh
  });

  if (!res.ok) {
    const err = await res.text();
    throw new Error(err || "Hủy chuyến thất bại");
  }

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
  const res = await fetch(`${MATCH_API}/Drivers/reject`, {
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

async function getPaymentToken() {
  let token = sessionStorage.getItem("payment_token");
  if (!token) {
    try {
      const res = await fetch(`${PAYMENT_API}/auth/login`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ email: "rider@swiftride.com", password: "123" })
      });
      if (res.ok) {
        const data = await res.json();
        token = data.accessToken;
        sessionStorage.setItem("payment_token", token);
      }
    } catch (e) {
      console.warn("Không login được PaymentService:", e);
    }
  }
  return token;
}

async function getRiderWallet(ownerId = "11111111-1111-1111-1111-111111111111") {
  try {
    const token = await getPaymentToken();
    const headers = { "Content-Type": "application/json" };
    if (token) headers["Authorization"] = `Bearer ${token}`;

    const res = await fetch(`${PAYMENT_API}/PaymentAccounts/owner/${encodeURIComponent(ownerId)}`, { headers });
    if (res.status === 404) {
      // Tự động tạo ví nếu rider chưa có
      const createRes = await fetch(`${PAYMENT_API}/PaymentAccounts`, {
        method: "POST",
        headers,
        body: JSON.stringify({
          ownerId: ownerId,
          accountType: "RIDER",
          currency: "VND",
          initialBalance: 200000
        })
      });
      if (createRes.ok) return await createRes.json();
    }
    if (!res.ok) return null;
    return await res.json();
  } catch (err) {
    console.error("Lỗi lấy ví:", err);
    return null;
  }
}

async function topUpWallet(accountId, amount) {
  const token = await getPaymentToken();
  const headers = { "Content-Type": "application/json" };
  if (token) headers["Authorization"] = `Bearer ${token}`;

  const res = await fetch(`${PAYMENT_API}/PaymentAccounts/${encodeURIComponent(accountId)}/topup`, {
    method: "POST",
    headers,
    body: JSON.stringify({ amount: Number(amount) })
  });

  if (!res.ok) {
    const err = await res.text();
    throw new Error(err || "Nạp tiền thất bại");
  }

  return res.json();
}

async function selectTripPaymentMethod(tripId, paymentMethod = "WALLET", paymentToken = null) {
  const res = await fetch(`${TRIP_API}/trips/${encodeURIComponent(tripId)}/payment-method`, {
    method: "POST",
    headers: { "Content-Type": "application/json" },
    body: JSON.stringify({
      paymentMethod: paymentMethod.toUpperCase(),
      paymentToken: paymentToken || (paymentMethod.toUpperCase() === "CARD" ? "tok_visa_default" : null)
    })
  });

  if (!res.ok) {
    const err = await res.text();
    throw new Error(err || "Chọn phương thức thanh toán thất bại");
  }

  return res.json();
}

async function getPaymentByTrip(tripId) {
  try {
    const res = await fetch(`${PAYMENT_API}/Payments/trip/${encodeURIComponent(tripId)}`);
    if (!res.ok) return null;
    return await res.json();
  } catch {
    return null;
  }
}
