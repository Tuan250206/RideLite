const outcome = JSON.parse(sessionStorage.getItem("tripOutcome") || "{}");
const normalizedStatus = String(outcome.status || "")
  .toLowerCase()
  .replace(/[\s_-]/g, "");

if (normalizedStatus === "cancelled" || normalizedStatus === "canceled") {
  document.getElementById("resultTitle").textContent = "Chuyến đi đã bị hủy";
  document.getElementById("resultMessage").textContent =
    outcome.reason || "Chuyến đi này đã bị hủy.";
} else if (outcome.reason) {
  document.getElementById("resultMessage").textContent = outcome.reason;
}
