(() => {
  const form = document.querySelector("#connectForm");
  const roleSelect = document.querySelector("#roleSelect");
  const userIdInput = document.querySelector("#userId");
  const connectButton = document.querySelector("#connectButton");
  const refreshButton = document.querySelector("#refreshButton");
  const list = document.querySelector("#notificationList");
  const dot = document.querySelector("#connectionDot");
  const connectionLabel = document.querySelector("#connectionLabel");
  const connectionDetail = document.querySelector("#connectionDetail");
  const historyDescription = document.querySelector("#historyDescription");
  const navUnread = document.querySelector("#navUnread");
  const totalCount = document.querySelector("#totalCount");
  const allCount = document.querySelector("#allCount");
  const unreadCount = document.querySelector("#unreadCount");
  const toastRegion = document.querySelector("#toastRegion");
  const filters = document.querySelectorAll(".filter-tab");

  let connection;
  let activeUserId = "";
  let activeRole = "rider";
  let currentFilter = "all";
  let notifications = [];

  const escapeForSelector = (value) => {
    if (window.CSS && typeof window.CSS.escape === "function") return window.CSS.escape(value);
    return value.replace(/[^a-zA-Z0-9_-]/g, (character) => `\\${character}`);
  };

  function setConnectionState(state, label, detail) {
    dot.className = `connection-indicator ${state}`;
    connectionLabel.textContent = label;
    connectionDetail.textContent = detail;
  }

  function displayUserId() {
    return activeRole === "driver" ? "All_Drivers" : activeUserId;
  }

  function setBusy(busy) {
    refreshButton.disabled = busy;
    list.setAttribute("aria-busy", String(busy));
  }

  function showEmpty(title, message) {
    list.replaceChildren();
    const state = document.createElement("div");
    state.className = "empty-state";
    const icon = document.createElement("div");
    icon.className = "empty-icon";
    icon.setAttribute("aria-hidden", "true");
    icon.textContent = "♧";
    const heading = document.createElement("strong");
    heading.textContent = title;
    const description = document.createElement("p");
    description.textContent = message;
    state.append(icon, heading, description);
    list.append(state);
  }

  function formatDate(value) {
    const date = new Date(value);
    if (Number.isNaN(date.getTime())) return "Vừa xong";
    return new Intl.DateTimeFormat("vi-VN", {
      day: "2-digit",
      month: "2-digit",
      year: "numeric",
      hour: "2-digit",
      minute: "2-digit"
    }).format(date);
  }

  function notificationKind(item) {
    const title = (item.title || "").toLocaleLowerCase("vi");
    if (title.includes("thanh toán")) return { name: "payment", icon: "$" };
    if (title.includes("chuyến") || title.includes("tài xế")) return { name: "trip", icon: "↗" };
    return { name: "general", icon: "♧" };
  }

  function createNotificationCard(item) {
    const card = document.createElement("article");
    const kind = notificationKind(item);
    card.className = `notification-card${item.isRead ? "" : " unread"}`;
    card.dataset.kind = kind.name;

    const icon = document.createElement("div");
    icon.className = "notification-icon";
    icon.setAttribute("aria-hidden", "true");
    icon.textContent = kind.icon;

    const content = document.createElement("div");
    content.className = "notification-content";
    const titleRow = document.createElement("div");
    titleRow.className = "notification-title-row";
    const title = document.createElement("h3");
    title.className = "notification-title";
    title.textContent = item.title || "Thông báo mới";
    titleRow.append(title);

    if (!item.isRead) {
      const unreadDot = document.createElement("span");
      unreadDot.className = "unread-dot";
      unreadDot.setAttribute("aria-label", "Chưa đọc");
      titleRow.append(unreadDot);
    }

    const message = document.createElement("p");
    message.className = "notification-message";
    message.textContent = item.message || "";

    const meta = document.createElement("div");
    meta.className = "notification-meta";
    const time = document.createElement("span");
    time.textContent = `◷ ${formatDate(item.createdAtUtc)}`;
    meta.append(time);
    if (item.correlationId) {
      const trace = document.createElement("span");
      trace.textContent = `Trace: ${item.correlationId}`;
      meta.append(trace);
    }
    content.append(titleRow, message, meta);

    const action = document.createElement(item.isRead ? "span" : "button");
    if (item.isRead) {
      action.className = "read-label";
      action.textContent = "Đã đọc";
    } else {
      action.className = "read-button";
      action.type = "button";
      action.dataset.notificationId = item.id;
      action.textContent = "Đánh dấu đã đọc";
      action.addEventListener("click", () => markAsRead(item.id, action));
    }

    card.append(icon, content, action);
    return card;
  }

  function renderNotifications() {
    const unread = notifications.filter((item) => !item.isRead).length;
    const visible = currentFilter === "unread"
      ? notifications.filter((item) => !item.isRead)
      : notifications;

    totalCount.textContent = String(notifications.length);
    allCount.textContent = String(notifications.length);
    unreadCount.textContent = String(unread);
    navUnread.textContent = String(unread);
    navUnread.hidden = unread === 0;

    if (visible.length === 0) {
      showEmpty(
        currentFilter === "unread" ? "Bạn đã xem hết rồi!" : "Chưa có thông báo nào",
        currentFilter === "unread"
          ? "Các thông báo mới sẽ xuất hiện tại đây."
          : "Khi có cập nhật chuyến đi hoặc thanh toán, bạn sẽ thấy tại đây."
      );
      return;
    }

    const fragment = document.createDocumentFragment();
    visible.forEach((item) => fragment.append(createNotificationCard(item)));
    list.replaceChildren(fragment);
  }

  async function loadHistory() {
    if (!activeUserId) {
      showEmpty("Sẵn sàng đón tin mới", "Kết nối tài khoản để xem thông báo chuyến đi và thanh toán.");
      return;
    }

    setBusy(true);
    try {
      const response = await fetch(`/api/notifications/${encodeURIComponent(displayUserId())}?take=100`, {
        headers: { Accept: "application/json" }
      });
      if (!response.ok) throw new Error(`Không tải được lịch sử (HTTP ${response.status}).`);
      notifications = await response.json();
      notifications.sort((left, right) => new Date(right.createdAtUtc) - new Date(left.createdAtUtc));
      historyDescription.textContent = activeRole === "driver"
        ? "Thông báo chuyến mới dành cho nhóm tài xế."
        : `Thông báo mới nhất dành cho ${activeUserId}.`;
      renderNotifications();
    } catch (error) {
      showEmpty("Chưa tải được lịch sử", error.message || "Hãy kiểm tra kết nối rồi thử lại.");
      showToast("Không tải được thông báo", error.message || "Yêu cầu gặp lỗi.");
    } finally {
      setBusy(false);
    }
  }

  async function markAsRead(notificationId, button) {
    button.disabled = true;
    try {
      const response = await fetch(
        `/api/notifications/${encodeURIComponent(displayUserId())}/${encodeURIComponent(notificationId)}/read`,
        { method: "PATCH" }
      );
      if (response.status === 404) throw new Error("Không tìm thấy thông báo này.");
      if (!response.ok) throw new Error(`Không thể cập nhật trạng thái (HTTP ${response.status}).`);
      notifications = notifications.map((item) =>
        item.id === notificationId ? { ...item, isRead: true } : item
      );
      renderNotifications();
    } catch (error) {
      button.disabled = false;
      showToast("Chưa thể đánh dấu đã đọc", error.message || "Hãy thử lại.");
    }
  }

  function showToast(title, message) {
    const toast = document.createElement("article");
    toast.className = "toast";
    const icon = document.createElement("span");
    icon.className = "toast-icon";
    icon.setAttribute("aria-hidden", "true");
    icon.textContent = "↗";
    const content = document.createElement("div");
    const heading = document.createElement("strong");
    heading.textContent = title;
    const detail = document.createElement("p");
    detail.textContent = message;
    content.append(heading, detail);
    const close = document.createElement("button");
    close.className = "toast-close";
    close.type = "button";
    close.setAttribute("aria-label", "Đóng thông báo");
    close.textContent = "×";
    close.addEventListener("click", () => toast.remove());
    toast.append(icon, content, close);
    toastRegion.prepend(toast);
    window.setTimeout(() => toast.remove(), 6500);
  }

  async function connect(userId, role) {
    if (typeof window.signalR === "undefined") {
      showToast("Chưa tải được SignalR", "Kiểm tra kết nối Internet rồi tải lại trang.");
      return;
    }

    if (connection) {
      await connection.stop();
      connection = undefined;
    }

    activeUserId = userId;
    activeRole = role;
    historyDescription.textContent = "Đang kết nối...";
    setConnectionState("connecting", "Đang kết nối", activeRole === "driver" ? "Nhóm tài xế" : activeUserId);
    connectButton.disabled = true;

    connection = new signalR.HubConnectionBuilder()
      .withUrl("/notifications")
      .withAutomaticReconnect()
      .configureLogging(signalR.LogLevel.Warning)
      .build();

    connection.on("ReceiveNotification", (title, message) => {
      showToast(title || "Thông báo mới", message || "Bạn có một cập nhật mới.");
      loadHistory();
    });

    connection.onreconnecting(() => setConnectionState("connecting", "Đang kết nối lại", activeUserId));
    connection.onreconnected(() => registerCurrentUser());
    connection.onclose(() => setConnectionState("", "Đã ngắt kết nối", "Nhấn kết nối để thử lại"));

    try {
      await connection.start();
      await registerCurrentUser();
      setConnectionState("online", "Đang trực tuyến", activeRole === "driver" ? "Nhóm tài xế" : activeUserId);
      showToast("Đã kết nối", "Bạn sẽ nhận thông báo mới ngay khi có cập nhật.");
      await loadHistory();
    } catch (error) {
      setConnectionState("", "Kết nối thất bại", "Kiểm tra service rồi thử lại");
      showToast("Không thể kết nối", error.message || "Hãy kiểm tra Notification Service.");
    } finally {
      connectButton.disabled = false;
    }
  }

  async function registerCurrentUser() {
    if (!connection || connection.state !== signalR.HubConnectionState.Connected) return;
    if (activeRole === "driver") {
      await connection.invoke("RegisterDriver");
    } else {
      await connection.invoke("RegisterUser", activeUserId);
    }
    setConnectionState("online", "Đang trực tuyến", activeRole === "driver" ? "Nhóm tài xế" : activeUserId);
  }

  form.addEventListener("submit", (event) => {
    event.preventDefault();
    const userId = userIdInput.value.trim();
    if (!userId) {
      userIdInput.focus();
      return;
    }
    connect(userId, roleSelect.value);
  });

  roleSelect.addEventListener("change", () => {
    const driverMode = roleSelect.value === "driver";
    userIdInput.disabled = driverMode;
    userIdInput.required = !driverMode;
    userIdInput.placeholder = driverMode
      ? "Tài xế sẽ nhận tin chuyến mới"
      : "Nhập Rider ID (ví dụ: rider-001)";
    if (driverMode) userIdInput.value = "All_Drivers";
    else if (userIdInput.value === "All_Drivers") userIdInput.value = "";
  });

  refreshButton.addEventListener("click", loadHistory);

  filters.forEach((filter) => {
    filter.addEventListener("click", () => {
      currentFilter = filter.dataset.filter;
      filters.forEach((item) => item.classList.toggle("selected", item === filter));
      renderNotifications();
    });
  });
})();
