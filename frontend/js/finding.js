const tripId = localStorage.getItem("currentTripId");

const statusEl = document.getElementById("status");
const tripIdEl = document.getElementById("tripId");
const driverInfoEl = document.getElementById("driverInfo");
const driverInfoStatusEl = document.getElementById("driverInfoStatus");
const timelineProgress = document.getElementById("timelineProgress");
const timeline = timelineProgress?.parentElement;

const POLLING_INTERVAL = 2000;
const SEARCH_TIMEOUT_DELAY = 5000;
const MAX_ERROR_INTERVAL = 10000;

let consecutiveErrors = 0;
let stopped = false;
let searchDeadlineReached = false;
let displayedDriverId = null;
let searchDeadlineTimeoutId;
let pollingTimeoutId;

if (tripIdEl) {
  tripIdEl.textContent = `Trip ID: ${tripId || "không có"}`;
}

function showStatus(message, type = "loading") {
  if (statusEl) {
    statusEl.textContent = message;
    statusEl.className = `status ${type}`;
  }
}

function stopSearch() {
  stopped = true;
  clearTimeout(pollingTimeoutId);
  clearTimeout(searchDeadlineTimeoutId);
}

function startProgress() {
  if (!timelineProgress) return;

  timelineProgress.addEventListener("animationend", () => {
    timeline?.setAttribute("aria-valuenow", "100");
  }, { once: true });
  timelineProgress.classList.add("is-filling");

  if (window.matchMedia("(prefers-reduced-motion: reduce)").matches) {
    timeline?.setAttribute("aria-valuenow", "100");
  }
}

async function showDriverInfo(driverId) {
  if (!driverInfoEl || displayedDriverId === driverId) return;

  displayedDriverId = driverId;
  driverInfoEl.hidden = false;
  document.getElementById("driverName").textContent = driverId;
  document.getElementById("driverVehicle").textContent = "Đang tải...";
  document.getElementById("driverLicensePlate").textContent = "Đang tải...";
  driverInfoStatusEl.textContent = "Đang tải thông tin tài xế...";

  try {
    const driver = await getDriver(driverId);
    if (displayedDriverId !== driverId) return;

    document.getElementById("driverName").textContent =
      driver.fullName || driverId;
    document.getElementById("driverVehicle").textContent =
      driver.vehicleType || "Chưa cập nhật";
    document.getElementById("driverLicensePlate").textContent =
      driver.licensePlate || "Chưa cập nhật";
    driverInfoStatusEl.textContent = "";
  } catch (error) {
    if (displayedDriverId !== driverId) return;

    console.error("Lỗi tải thông tin tài xế:", error);
    document.getElementById("driverName").textContent = driverId;
    document.getElementById("driverVehicle").textContent = "Chưa tải được";
    document.getElementById("driverLicensePlate").textContent = "Chưa tải được";
    driverInfoStatusEl.textContent =
      "Đã tìm thấy tài xế, nhưng chưa tải được thông tin chi tiết.";
  }
}

function normalizeStatus(status) {
  return String(status || "")
    .toLowerCase()
    .replace(/[\s_-]/g, "");
}

function isTripFailed(status) {
  return [
    "nodriver",
    "nodriveravailable",
    "driverunavailable",
    "failed",
    "unsuccessful",
    "rejected"
  ].includes(normalizeStatus(status));
}

function getNextPollingInterval() {
  if (consecutiveErrors === 0) {
    return POLLING_INTERVAL;
  }

  return Math.min(
    POLLING_INTERVAL * (2 ** (consecutiveErrors - 1)),
    MAX_ERROR_INTERVAL
  );
}

function finishWithNoDriver(trip) {
  localStorage.removeItem("pendingDriverInvite");
  sessionStorage.setItem("tripOutcome", JSON.stringify({
    status: trip?.status || "Failed",
    reason: trip?.cancellationReason || ""
  }));
  window.location.href = "no-driver.html";
}

async function checkTripStatus() {
  if (stopped) return;

  try {
    const trip = await getTrip(tripId);

    if (stopped) return;

    console.log("TripService response:", trip);

    if (trip?.driverId && normalizeStatus(trip.status) === "accepted") {
      stopSearch();
      localStorage.setItem("matchedTrip", JSON.stringify(trip));
      localStorage.removeItem("pendingDriverInvite");
      window.location.href = "matched.html";
      return;
    }

    const normalizedStatus = normalizeStatus(trip?.status);
    if (isTripFailed(trip?.status) || normalizedStatus === "cancelled" ||
        normalizedStatus === "canceled") {
      stopSearch();
      finishWithNoDriver(trip);
      return;
    }

    if (trip?.driverId) {
      localStorage.setItem("pendingDriverInvite", JSON.stringify({
        tripId: trip.tripId,
        driverId: trip.driverId
      }));
      showDriverInfo(trip.driverId);
      showStatus(
        "Đã tìm thấy tài xế gần bạn. Đang chờ tài xế xác nhận chuyến...",
        "loading"
      );
    }

    consecutiveErrors = 0;
    if (!trip?.driverId) {
      if (searchDeadlineReached) {
        showStatus(
          "Thanh thời gian đã đầy. Hệ thống vẫn đang xác nhận kết quả tìm tài xế...",
          "loading"
        );
      } else {
        showStatus(
          "Đang tìm tài xế... Hệ thống sẽ tự cập nhật khi có kết quả.",
          "loading"
        );
      }
    }
  } catch (error) {
    if (stopped) return;

    console.error("Lỗi kiểm tra chuyến đi:", error);
    showStatus(
      searchDeadlineReached
        ? "Đã hết 5 giây nhưng chưa xác minh được kết quả do mất kết nối. Đang thử kiểm tra lại..."
        : "Chưa kết nối được với TripService. Đang tự thử lại...",
      searchDeadlineReached ? "error" : "loading"
    );
    consecutiveErrors++;
  }

  if (!stopped) {
    pollingTimeoutId = setTimeout(
      checkTripStatus,
      getNextPollingInterval()
    );
  }
}

if (!tripId) {
  stopSearch();
  showStatus(
    "Không tìm thấy TripId. Vui lòng quay lại trang đặt xe.",
    "error"
  );
} else {
  showStatus(
    "Đang kết nối với TripService để kiểm tra chuyến đi...",
    "loading"
  );

  startProgress();

  searchDeadlineTimeoutId = setTimeout(() => {
    if (!stopped) {
      searchDeadlineReached = true;
      clearTimeout(pollingTimeoutId);
      showStatus("Đã hết thời gian chờ. Đang xác nhận kết quả...", "loading");
      checkTripStatus();
    }
  }, SEARCH_TIMEOUT_DELAY);

  checkTripStatus();
}
