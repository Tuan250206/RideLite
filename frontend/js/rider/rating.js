let selectedRating = 5; // Mặc định 5 sao

/**
 * Khởi tạo và xử lý logic đánh giá tài xế
 * @param {string} tripId - Mã chuyến đi
 * @param {string} tripStatus - Trạng thái hiện tại của chuyến đi
 */
export function setupRatingModule(tripId, tripStatus) {
    const ratingSection = document.getElementById("ratingSection");
    if (!ratingSection) return;

    // Chỉ hiển thị khung đánh giá khi chuyến đi ở trạng thái Completed
    if (tripStatus === "Completed") {
        ratingSection.style.display = "block";
    } else {
        ratingSection.style.display = "none";
        return;
    }

    // Xử lý sự kiện chọn số sao
    const starContainer = document.getElementById("starContainer");
    if (starContainer) {
        const stars = starContainer.querySelectorAll(".star");
        stars.forEach((star, index) => {
            // Tô sáng mặc định theo số sao đã chọn
            if (index < selectedRating) star.style.color = "#f1c40f";

            star.onclick = (e) => {
                selectedRating = Number(e.target.getAttribute("data-value"));
                stars.forEach((s, idx) => {
                    s.style.color = idx < selectedRating ? "#f1c40f" : "#bdc3c7";
                });
            };
        });
    }

    // Xử lý sự kiện nút gửi đánh giá
    const btnSubmitRating = document.getElementById("btnSubmitRating");
    if (btnSubmitRating) {
        // Tránh bị gán nhiều lần sự kiện nếu hàm gọi lại nhiều định kỳ (setInterval)
        if (btnSubmitRating.dataset.initialized) return;
        btnSubmitRating.dataset.initialized = "true";

        btnSubmitRating.onclick = async () => {
            if (!tripId) return;

            try {
                const response = await fetch(
                    `http://localhost:5002/api/trips/${encodeURIComponent(tripId)}/rate`,
                    {
                        method: "POST",
                        headers: { "Content-Type": "application/json" },
                        body: JSON.stringify({ rating: selectedRating })
                    }
                );

                if (!response.ok) {
                    const errData = await response.json();
                    throw new Error(errData.message || `Không thể gửi đánh giá (HTTP ${response.status}).`);
                }

                alert("Cảm ơn bạn đã đánh giá tài xế!");
                ratingSection.style.display = "none"; // Ẩn đi sau khi gửi thành công
            } catch (error) {
                console.error("Lỗi khi gửi đánh giá:", error);
                alert(error.message);
            }
        };
    }
}