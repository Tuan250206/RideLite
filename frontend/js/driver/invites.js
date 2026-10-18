const DRIVER_POLL_INTERVAL = 2000;
let invitePollingId;
let isLoadingInvite = false;
let isActionInProgress = false;
let rejectedDriverId = null;

const tripIdInput = document.getElementById("tripId");
const driverIdInput = document.getElementById("driverId");
const status = document.getElementById("status");
const invite = document.getElementById("invite");
const btnAccept = document.getElementById("btnAccept");
const btnReject = document.getElementById("btnReject");
const loadInviteButton = document.getElementById("loadInviteButton");

function setStatus(message, type = "loading") {
  status.textContent = message;
  status.className = `status ${type}`;
}

function startInvitePolling() {
  if (invitePollingId) return;
  invitePollingId = setInterval(() => loadInvite(true), DRIVER_POLL_INTERVAL);
}

function stopInvitePolling() {
  clearInterval(invitePollingId);
  invitePollingId = null;
}

async function loadInvite(silent = false) {
  if (isLoadingInvite || isActionInProgress) return;

  const tripId = tripIdInput.value.trim();
  const enteredDriverId = driverIdInput.value.trim();

  if (!tripId) {
    if (!silent) setStatus("Nhập Trip ID để kiểm tra lời mời.", "error");
    return;
  }

  isLoadingInvite = true;
  if (!silent) {
    loadInviteButton.disabled = true;
    setStatus("Đang kiểm tra lời mời...");
  }

  try {
    const trip = await getTrip(tripId);
    if (trip.status !== "Requested") {
      invite.hidden = true;
      stopInvitePolling();
      setStatus(
        trip.status === "Accepted"
          ? "Chuyến đã được tài xế nhận."
          : `Chuyến không còn chờ tài xế. Trạng thái: ${trip.status}.`,
        trip.status === "Accepted" ? "success" : "error"
      );
      return;
    }

    if (!trip.driverId) {
      invite.hidden = true;
      setStatus("Chưa có tài xế được đề xuất. Đang tự kiểm tra lại...");
      startInvitePolling();
      return;
    }

    if (rejectedDriverId &&
        trip.driverId.toLowerCase() === rejectedDriverId.toLowerCase()) {
      setStatus("Đã gửi từ chối. Đang chờ hệ thống đề xuất tài xế tiếp theo...");
      startInvitePolling();
      return;
    }

    const assignmentChanged = Boolean(
      enteredDriverId &&
      trip.driverId.toLowerCase() !== enteredDriverId.toLowerCase()
    );
    if (assignmentChanged) {
      rejectedDriverId = null;
    }

    driverIdInput.value = trip.driverId;
    localStorage.setItem("pendingDriverInvite", JSON.stringify({
      tripId: trip.tripId,
      driverId: trip.driverId
    }));
    document.getElementById("showTripId").textContent = trip.tripId;
    document.getElementById("showDriverId").textContent = trip.driverId;
    invite.hidden = false;
    btnAccept.disabled = false;
    btnReject.disabled = false;
    setStatus(
      assignmentChanged
        ? `Chuyến đã được chuyển sang tài xế ${trip.driverId}. Lời mời đã cập nhật.`
        : "Có lời mời chuyến — chọn Nhận hoặc Từ chối",
      assignmentChanged ? "success" : "loading"
    );
    startInvitePolling();
  } catch (error) {
    setStatus(`Lỗi kiểm tra lời mời: ${error.message}`, "error");
  } finally {
    isLoadingInvite = false;
    loadInviteButton.disabled = false;
  }
}

async function acceptTrip() {
  const tripId = tripIdInput.value.trim();
  const driverId = driverIdInput.value.trim();
  isActionInProgress = true;
  btnAccept.disabled = true;
  btnReject.disabled = true;
  setStatus("Đang gửi xác nhận nhận chuyến...");

  try {
    await acceptTripForDriver(tripId, driverId);
    localStorage.removeItem("pendingDriverInvite");
    stopInvitePolling();
    setStatus("Đã nhận chuyến. TripService đã cập nhật trạng thái.", "success");
  } catch (error) {
    setStatus("Lỗi: " + error.message, "error");
    btnAccept.disabled = false;
    btnReject.disabled = false;
  } finally {
    isActionInProgress = false;
  }
}

async function rejectTrip() {
  const tripId = tripIdInput.value.trim();
  const driverId = driverIdInput.value.trim();
  isActionInProgress = true;
  btnAccept.disabled = true;
  btnReject.disabled = true;
  setStatus("Đang gửi từ chối...");

  try {
    const trip = await getTrip(tripId);
    if (String(trip.driverId).toLowerCase() !== driverId.toLowerCase() ||
        trip.status !== "Requested") {
      throw new Error("Chuyến này không còn được đề xuất cho tài xế này.");
    }

    await rejectDriver(tripId, driverId, trip.pickupLat, trip.pickupLng);
    localStorage.removeItem("pendingDriverInvite");
    rejectedDriverId = driverId;
    setStatus("Đã từ chối. Đang chờ hệ thống đề xuất tài xế tiếp theo...", "success");
    startInvitePolling();
  } catch (error) {
    setStatus("Lỗi: " + error.message, "error");
    btnAccept.disabled = false;
    btnReject.disabled = false;
  } finally {
    isActionInProgress = false;
  }
}

loadInviteButton.addEventListener("click", () => loadInvite());
btnAccept.addEventListener("click", acceptTrip);
btnReject.addEventListener("click", rejectTrip);

const savedInvite = JSON.parse(
  localStorage.getItem("pendingDriverInvite") || "{}"
);
if (savedInvite.tripId) {
  tripIdInput.value = savedInvite.tripId;
  if (savedInvite.driverId) driverIdInput.value = savedInvite.driverId;
  loadInvite();
}
