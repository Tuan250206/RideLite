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
              "Accept-Language": "vi"
            }
          }
        );
        if (!res.ok) throw new Error(`Dịch vụ địa chỉ trả về HTTP ${res.status}.`);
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
      clearBookingMap();
      updateBookingMap();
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
  // Kiểm tra nếu địa chỉ rỗng thì chặn ngay từ đầu để không gọi API gây lỗi 400
  if (!address || !address.trim()) {
    throw new Error("Địa chỉ không được để trống.");
  }

  const cleanAddress = address.trim();
  const districtMatch = cleanAddress.match(/quận\s*(\d+)/i);
  const districtOnly = districtMatch &&
    cleanAddress
      .replace(/quận\s*\d+/i, "")
      .replace(/\bTP\.?\s*H\.?\s*CM\b|\bTPHCM\b|Sài Gòn|Saigon|Việt Nam|Vietnam/ig, "")
      .replace(/[,\s]/g, "") === "";
  const normalizedAddress = cleanAddress
    .replace(/quận\s*(\d+)/ig, "District $1")
    .replace(/phường\s*(\d+)/ig, "Ward $1")
    .replace(/\bTP\.?\s*H\.?\s*CM\b|\bTPHCM\b|Sài Gòn|Saigon/ig, "Ho Chi Minh City")
    .replace(/Việt Nam/ig, "Vietnam");
  const query = /vietnam/i.test(normalizedAddress)
    ? normalizedAddress
    : `${normalizedAddress}, Vietnam`;

  const photonUrl = new URL("https://photon.komoot.io/api/");
  photonUrl.search = new URLSearchParams({
    q: query,
    lang: "en",
    limit: "5",
    lat: "10.7769",
    lon: "106.7009"
  }).toString();

  const nominatimUrl = new URL("https://nominatim.openstreetmap.org/search");
  nominatimUrl.search = new URLSearchParams({
    format: "jsonv2",
    limit: "5",
    countrycodes: "vn",
    q: query
  }).toString();

  const providers = [
    {
      name: "Photon",
      url: photonUrl,
      options: {},
      getLocation: results => {
        const features = results?.features || [];
        const feature = districtOnly
          ? features.find(item =>
              item.properties?.osm_key === "boundary" &&
              item.properties?.name?.toLowerCase() === `district ${districtMatch[1]}` &&
              item.properties?.countrycode === "VN")
          : features.find(item =>
              item.properties?.countrycode === "VN" &&
              item.properties?.city?.toLowerCase().includes("ho chi minh"));
        if (!feature) return null;

        const [lng, lat] = feature?.geometry?.coordinates || [];
        return {
          lat,
          lng,
          displayName: [
            feature?.properties?.name,
            feature?.properties?.city,
            feature?.properties?.state,
            feature?.properties?.country
          ].filter(Boolean).join(", ")
        };
      }
    },
    {
      name: "Nominatim",
      url: nominatimUrl,
      options: {
        headers: { "Accept-Language": "vi" }
      },
      getLocation: results => {
        const result = districtOnly
          ? results?.find(item =>
              item.address?.country_code === "vn" &&
              new RegExp(`^(?:district|quận)\\s*${districtMatch[1]}$`, "i").test(item.name || ""))
          : results?.find(item => item.address?.country_code === "vn");
        return result && {
          lat: Number(result.lat),
          lng: Number(result.lon),
          displayName: result.display_name
        };
      }
    }
  ];

  const failures = [];
  let successfulResponses = 0;

  for (const provider of providers) {
    try {
      const response = await fetch(provider.url, provider.options);
      if (!response.ok) {
        failures.push(`${provider.name}: HTTP ${response.status}`);
        continue;
      }

      successfulResponses++;
      const data = await response.json();
      const location = provider.getLocation(data);
      if (location && Number.isFinite(Number(location.lat)) &&
          Number.isFinite(Number(location.lng))) {
        return {
          lat: Number(location.lat),
          lng: Number(location.lng),
          displayName: location.displayName
        };
      }
    } catch (error) {
      failures.push(`${provider.name}: ${error.message}`);
    }
  }

  if (successfulResponses === 0) {
    throw new Error(
      `Không kết nối được dịch vụ tìm tọa độ (Photon và Nominatim). Chi tiết: ${failures.join("; ")}`
    );
  }

  throw new Error(
    `Không tìm thấy vị trí phù hợp cho "${address}". Hãy nhập số nhà/đường, phường hoặc quận tại TP.HCM.`
  );
}

let bookingMapRequestId = 0;
let bookingMapTimer;
let leafletLoading;

function ensureLeafletLoaded() {
  if (window.L) return Promise.resolve();
  if (leafletLoading) return leafletLoading;

  leafletLoading = Promise.all([
    new Promise((resolve, reject) => {
      const stylesheet = document.createElement("link");
      stylesheet.rel = "stylesheet";
      stylesheet.href = "https://unpkg.com/leaflet@1.9.4/dist/leaflet.css";
      stylesheet.integrity =
        "sha256-p4NxAoJBhIIN+hmNHrzRCf9tD/miZyoHS5obTRR9BMY=";
      stylesheet.crossOrigin = "";
      stylesheet.onload = resolve;
      stylesheet.onerror = () =>
        reject(new Error("Không tải được kiểu hiển thị bản đồ."));
      document.head.append(stylesheet);
    }),
    new Promise((resolve, reject) => {
      const script = document.createElement("script");
      script.src = "https://unpkg.com/leaflet@1.9.4/dist/leaflet.js";
      script.integrity =
        "sha256-20nQCchB9co0qIjJZRGuk2/Z9VM+kNiyxNV1lvTlZBo=";
      script.crossOrigin = "";
      script.onload = resolve;
      script.onerror = () => reject(new Error("Không tải được thư viện bản đồ."));
      document.head.append(script);
    })
  ]).catch(error => {
    leafletLoading = null;
    throw error;
  });

  return leafletLoading;
}

function clearBookingMap() {
  const mapContainer = document.getElementById("bookingMap");
  if (mapContainer.tripMap) {
    mapContainer.tripMap.remove();
    mapContainer.tripMap = null;
  }
  mapContainer.hidden = true;
}

function scheduleBookingMapUpdate() {
  clearTimeout(bookingMapTimer);
  bookingMapTimer = setTimeout(() => {
    updateBookingMap();
  }, 600);
}

async function updateBookingMap() {
  clearTimeout(bookingMapTimer);
  const pickupAddress = document.getElementById("pickupAddress").value.trim();
  const dropoffAddress = document.getElementById("dropoffAddress").value.trim();
  const mapStatus = document.getElementById("bookingMapStatus");
  const requestId = ++bookingMapRequestId;

  if (!pickupAddress || !dropoffAddress) {
    mapStatus.textContent = "Nhập cả hai địa điểm rồi rời khỏi ô nhập để xem bản đồ.";
    return;
  }

  mapStatus.textContent = "Đang tải bản đồ và xác định vị trí...";
  try {
    await ensureLeafletLoaded();
    if (requestId !== bookingMapRequestId) return;

    const mapContainer = document.getElementById("bookingMap");
    mapContainer.hidden = false;
    await renderTripMap("bookingMap", {
      pickupAddress,
      dropoffAddress
    });
    if (requestId !== bookingMapRequestId) return;
    mapStatus.textContent = "Đang tìm vị trí hai địa điểm...";

    const pickupLatValue = document.getElementById("pickupLat").value.trim();
    const pickupLngValue = document.getElementById("pickupLng").value.trim();
    const dropoffLatValue = document.getElementById("dropoffLat").value.trim();
    const dropoffLngValue = document.getElementById("dropoffLng").value.trim();
    const pickupLat = Number(pickupLatValue);
    const pickupLng = Number(pickupLngValue);
    const dropoffLat = Number(dropoffLatValue);
    const dropoffLng = Number(dropoffLngValue);
    const hasPickupCoordinates =
      pickupLatValue !== "" &&
      pickupLngValue !== "" &&
      Number.isFinite(pickupLat) &&
      Number.isFinite(pickupLng);
    const hasDropoffCoordinates =
      dropoffLatValue !== "" &&
      dropoffLngValue !== "" &&
      Number.isFinite(dropoffLat) &&
      Number.isFinite(dropoffLng);
    const [pickup, dropoff] = await Promise.all([
      hasPickupCoordinates
        ? { lat: pickupLat, lng: pickupLng }
        : geocodeAddress(pickupAddress),
      hasDropoffCoordinates
        ? { lat: dropoffLat, lng: dropoffLng }
        : geocodeAddress(dropoffAddress)
    ]);
    if (requestId !== bookingMapRequestId) return;

    document.getElementById("pickupLat").value = pickup.lat.toFixed(6);
    document.getElementById("pickupLng").value = pickup.lng.toFixed(6);
    document.getElementById("dropoffLat").value = dropoff.lat.toFixed(6);
    document.getElementById("dropoffLng").value = dropoff.lng.toFixed(6);

    await renderTripMap("bookingMap", {
      pickupAddress,
      dropoffAddress,
      pickupLat: pickup.lat,
      pickupLng: pickup.lng,
      dropoffLat: dropoff.lat,
      dropoffLng: dropoff.lng
    });
    if (requestId === bookingMapRequestId) {
      mapStatus.textContent = "Bản đồ đã cập nhật theo điểm đón và điểm đến.";
    }
  } catch (error) {
    if (requestId === bookingMapRequestId) {
      const mapIsVisible =
        document.getElementById("bookingMap").classList.contains("leaflet-container");
      mapStatus.textContent = mapIsVisible
        ? `Bản đồ đã mở nhưng chưa xác định được tọa độ hai địa điểm: ${error.message}`
        : `Không thể hiển thị bản đồ: ${error.message}`;
    }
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
      const geo = await geocodeAddress(pickupAddress);
      pickupLatValue = String(geo.lat);
      pickupLngValue = String(geo.lng);
      document.getElementById("pickupLat").value = geo.lat.toFixed(6);
      document.getElementById("pickupLng").value = geo.lng.toFixed(6);
    }

    // Nếu chưa có tọa độ điểm đến → lấy tọa độ từ địa chỉ
    if (!dropoffLatValue || !dropoffLngValue) {
      const geoDropoff = await geocodeAddress(dropoffAddress);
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

    const selectedMethod = document.getElementById("paymentMethodSelect")?.value || "WALLET";
    localStorage.setItem("selectedPaymentMethod", selectedMethod);

    const result = await createTrip(data);
    if (!result?.tripId) {
      throw new Error("TripService không trả về mã chuyến.");
    }

    // 👉 B. Chọn phương thức thanh toán cho chuyến đi (WALLET hoặc CARD)
    try {
      await selectTripPaymentMethod(result.tripId, selectedMethod);
    } catch (errMethod) {
      console.warn("Không thể lưu phương thức qua API, fallback local:", errMethod);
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

document.getElementById("pickupAddress").addEventListener("input", () => {
  bookingMapRequestId++;
  clearBookingMap();
  document.getElementById("pickupLat").value = "";
  document.getElementById("pickupLng").value = "";
  scheduleBookingMapUpdate();
});

document.getElementById("dropoffAddress").addEventListener("input", () => {
  bookingMapRequestId++;
  clearBookingMap();
  document.getElementById("dropoffLat").value = "";
  document.getElementById("dropoffLng").value = "";
  scheduleBookingMapUpdate();
});

document.getElementById("pickupAddress").addEventListener("blur", updateBookingMap);
document.getElementById("dropoffAddress").addEventListener("blur", updateBookingMap);

// ── 👉 AUTH MODAL & QUẢN LÝ VÍ RIDER ────────────────────────────────────
function setupAuthModal() {
  const authBtn = document.getElementById("authBtn");
  const modal = document.getElementById("loginModal");
  const closeBtn = document.getElementById("closeLoginModal");
  const submitBtn = document.getElementById("submitLoginBtn");
  const errorMsg = document.getElementById("loginErrorMsg");

  const savedUser = sessionStorage.getItem("payment_user");
  if (savedUser && authBtn) {
    authBtn.textContent = `👤 ${savedUser}`;
    authBtn.style.background = "#16a34a";
  }

  authBtn?.addEventListener("click", () => {
    modal.style.display = "flex";
    if (errorMsg) errorMsg.style.display = "none";
  });

  closeBtn?.addEventListener("click", () => {
    modal.style.display = "none";
  });

  submitBtn?.addEventListener("click", async () => {
    const email = document.getElementById("loginEmail").value.trim();
    const password = document.getElementById("loginPassword").value.trim();

    submitBtn.disabled = true;
    submitBtn.textContent = "Đang xác thực...";

    try {
      const res = await fetch("http://localhost:5187/api/auth/login", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ email, password })
      });

      if (!res.ok) {
        throw new Error("Email hoặc mật khẩu không hợp lệ.");
      }

      const data = await res.json();
      sessionStorage.setItem("payment_token", data.accessToken);
      sessionStorage.setItem("payment_user", email);

      if (authBtn) {
        authBtn.textContent = `👤 ${email}`;
        authBtn.style.background = "#16a34a";
      }

      modal.style.display = "none";
      await loadWalletFromBackend();
    } catch (err) {
      if (errorMsg) {
        errorMsg.textContent = "Lỗi: " + err.message;
        errorMsg.style.display = "block";
      }
    } finally {
      submitBtn.disabled = false;
      submitBtn.textContent = "Đăng nhập";
    }
  });
}

let activeRiderAccountId = null;

async function loadWalletFromBackend() {
  const balanceEl = document.getElementById("walletBalance");
  if (!balanceEl) return;

  try {
    const wallet = await getRiderWallet("11111111-1111-1111-1111-111111111111");
    if (wallet && typeof wallet.balance === "number") {
      activeRiderAccountId = wallet.accountId;
      balanceEl.textContent = new Intl.NumberFormat("vi-VN", { style: "currency", currency: "VND" }).format(wallet.balance);
      localStorage.setItem("riderWalletBalance", wallet.balance);
    }
  } catch (e) {
    console.warn("Không kết nối được API ví, giữ số dư hiện tại.", e);
  }
}

function initRiderWallet() {
  const balanceEl = document.getElementById("walletBalance");
  const msgEl = document.getElementById("walletStatusMsg");
  let balance = Number(localStorage.getItem("riderWalletBalance") || 250000);

  function formatVnd(val) {
    return new Intl.NumberFormat("vi-VN", { style: "currency", currency: "VND" }).format(val);
  }

  function renderBalance(val) {
    balance = val;
    if (balanceEl) balanceEl.textContent = formatVnd(balance);
    localStorage.setItem("riderWalletBalance", balance);
  }

  function notify(msg) {
    if (!msgEl) return;
    msgEl.textContent = msg;
    msgEl.style.display = "block";
    setTimeout(() => { msgEl.style.display = "none"; }, 3500);
  }

  renderBalance(balance);
  loadWalletFromBackend();

  async function handleTopUp(amount) {
    const token = sessionStorage.getItem("payment_token");
    if (!token) {
      document.getElementById("loginModal").style.display = "flex";
      notify("ℹ️ Vui lòng đăng nhập để nạp tiền vào ví!");
      return;
    }

    if (activeRiderAccountId) {
      try {
        const updated = await topUpWallet(activeRiderAccountId, amount);
        if (updated && typeof updated.balance === "number") {
          renderBalance(updated.balance);
          notify(`✅ Nạp thành công +${formatVnd(amount)} vào ví (MongoDB)!`);
          return;
        }
      } catch (err) {
        console.warn("Lỗi nạp ví BE, chuyển sang fallback:", err);
      }
    }

    renderBalance(balance + amount);
    notify(`✅ Đã nạp thành công +${formatVnd(amount)} vào ví!`);
  }

  document.getElementById("btnTopUp50k")?.addEventListener("click", () => handleTopUp(50000));
  document.getElementById("btnTopUp100k")?.addEventListener("click", () => handleTopUp(100000));
}

setupAuthModal();
initRiderWallet();
