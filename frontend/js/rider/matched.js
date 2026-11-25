import { setupRatingModule } from "./rating.js";

const urlParams = new URLSearchParams(window.location.search);
const tripId = urlParams.get("tripId") || localStorage.getItem("currentTripId");

let isLoadingTrip = false;
let renderedMap = false;
let cachedDriverId = null;
let cachedDriverInfo = null;

function addTripInfo(label, value) {
    const row = document.createElement("div");
    const labelElement = document.createElement("strong");
    labelElement.textContent = `${label}: `;
    row.append(labelElement, document.createTextNode(value || "Đang cập nhật..."));
    document.getElementById("tripInfo").append(row);
}

async function getDriverInfo(driverId) {
    if (!driverId) return null;
    if (driverId === cachedDriverId && cachedDriverInfo) return cachedDriverInfo;

    const response = await fetch(
        `http://localhost:5117/api/Drivers/${encodeURIComponent(driverId)}`
    );
    if (!response.ok) {
        throw new Error(`Không tải được thông tin tài xế (HTTP ${response.status}).`);
    }

    cachedDriverId = driverId;
    cachedDriverInfo = await response.json();
    return cachedDriverInfo;
}

async function loadMatchedTrip() {
    if (isLoadingTrip) return;
    isLoadingTrip = true;

    try {
        if (!tripId) {
            throw new Error("Không tìm thấy mã chuyến. Hãy đặt chuyến từ giao diện khách hàng.");
        }

        const response = await fetch(
            `http://localhost:5002/api/trips/${encodeURIComponent(tripId)}`
        );
        if (!response.ok) {
            throw new Error(`Không tải được chuyến đi (HTTP ${response.status}).`);
        }

        const trip = await response.json();
        const tripInfo = document.getElementById("tripInfo");
        const heading = document.querySelector(".container h2");
        const cancelButton = document.getElementById("cancelTripBtn");
        tripInfo.replaceChildren();

        if (trip.status === "Cancelled" || trip.status === "Failed") {
            heading.textContent = "Chuyến đi đã bị hủy";
            cancelButton.disabled = true;
            cancelButton.hidden = true;
        } else if (trip.status === "Completed") {
            heading.textContent = "Chuyến đi đã hoàn thành";
            cancelButton.disabled = true;
            cancelButton.hidden = true;

            // 👉 C. Hiển thị thông tin Hóa đơn thanh toán
            const receiptSection = document.getElementById("receiptSection");
            if (receiptSection) {
                receiptSection.style.display = "block";
                const method = trip.paymentMethod || localStorage.getItem("selectedPaymentMethod") || "WALLET";
                const fareFormatted = new Intl.NumberFormat("vi-VN", {
                    style: "currency",
                    currency: "VND",
                    maximumFractionDigits: 0
                }).format(Number(trip.finalFare) || 0);

                document.getElementById("receiptMethod").textContent = 
                    method === "CARD" ? "💳 Thẻ ngân hàng / Visa (CARD)" : "💳 Ví SwiftRide (WALLET)";
                document.getElementById("receiptFare").textContent = fareFormatted;
                document.getElementById("receiptTime").textContent = new Date().toLocaleTimeString("vi-VN");
                document.getElementById("receiptId").textContent = trip.tripId;

                // Nếu thanh toán bằng ví, trừ tiền ví Rider trong bộ nhớ giao diện
                const paidKey = `trip_paid_${trip.tripId}`;
                if (method === "WALLET" && !localStorage.getItem(paidKey) && Number(trip.finalFare) > 0) {
                    let currentBal = Number(localStorage.getItem("riderWalletBalance") || 250000);
                    currentBal = Math.max(0, currentBal - Number(trip.finalFare));
                    localStorage.setItem("riderWalletBalance", currentBal);
                    localStorage.setItem(paidKey, "true");
                }
            }
        } else {
            heading.textContent = "🎉 Tài xế đã nhận chuyến đi của bạn!";
            cancelButton.disabled = false;
            cancelButton.hidden = false;
        }

        setupRatingModule(trip.tripId, trip.status);

        addTripInfo("Điểm đón", trip.pickupAddress);
        addTripInfo("Điểm trả", trip.dropoffAddress);
        addTripInfo("Trạng thái", trip.status);
        addTripInfo(
            "Giá chuyến đi",
            new Intl.NumberFormat("vi-VN", {
                style: "currency",
                currency: "VND",
                maximumFractionDigits: 0
            }).format(Number(trip.finalFare) || 0)
        );

        if (trip.driverId) {
            try {
                const driver = await getDriverInfo(trip.driverId);
                addTripInfo("Tên tài xế", driver.fullName);
                addTripInfo("Biển số xe", driver.licensePlate);
            } catch (error) {
                console.error("Lỗi tải thông tin tài xế:", error);
                addTripInfo("Tên tài xế", "Chưa tải được thông tin tài xế");
                addTripInfo("Biển số xe", "Chưa tải được thông tin tài xế");
            }
        } else {
            addTripInfo("Tên tài xế", "Đang tìm tài xế...");
            addTripInfo("Biển số xe", "Đang cập nhật...");
        }

        if (!renderedMap) {
            try {
                await renderTripMap("map", trip);
                renderedMap = true;
            } catch (error) {
                console.error("Lỗi hiển thị bản đồ:", error);
                addTripInfo("Bản đồ", error.message);
            }
        }
    } finally {
        isLoadingTrip = false;
    }
}

loadMatchedTrip().catch(error => {
    console.error("Lỗi tải thông tin chuyến:", error);
    document.getElementById("tripInfo").textContent = error.message;
});

setInterval(() => {
    loadMatchedTrip().catch(error => {
        console.error("Lỗi cập nhật thông tin chuyến:", error);
    });
}, 3000);

document.getElementById("cancelTripBtn").addEventListener("click", async () => {
    if (!tripId || !confirm("Bạn có chắc chắn muốn hủy chuyến đi này không?")) return;

    try {
        const response = await fetch(
            `http://localhost:5002/api/trips/${encodeURIComponent(tripId)}/cancel`,
            {
                method: "POST",
                headers: { "Content-Type": "application/json" }
            }
        );
        if (!response.ok) {
            throw new Error(`Không thể hủy chuyến (HTTP ${response.status}).`);
        }

        await loadMatchedTrip();
    } catch (error) {
        console.error("Lỗi khi hủy chuyến:", error);
        alert(error.message);
    }
});
