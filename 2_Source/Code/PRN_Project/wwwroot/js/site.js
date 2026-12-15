// Kết nối SignalR cơ bản: Tự động làm mới dữ liệu khi có thay đổi từ trình duyệt/người dùng khác
(function () {
    if (typeof signalR === "undefined") {
        return;
    }

    let isSubmittingForm = false;
    let reloadTimer = null;

    document.addEventListener("submit", function () {
        isSubmittingForm = true;
    });

    const connection = new signalR.HubConnectionBuilder()
        .withUrl("/cemsHub")
        .withAutomaticReconnect()
        .build();

    connection.on("DataChanged", function () {
        if (isSubmittingForm) {
            return;
        }

        const path = window.location.pathname.toLowerCase();
        const activeTag = document.activeElement ? document.activeElement.tagName : "";
        const isTyping = activeTag === "INPUT" || activeTag === "TEXTAREA" || activeTag === "SELECT";
        const isModalOpen = document.querySelector(".modal.show") !== null;
        const isFormPage = path.includes("/create") || path.includes("/edit");

        // Chỉ tự động tải lại khi người dùng đang xem danh sách/chi tiết (không đang gõ form hay mở modal)
        if (!isTyping && !isModalOpen && !isFormPage) {
            clearTimeout(reloadTimer);
            reloadTimer = setTimeout(function () {
                if (!isSubmittingForm) {
                    window.location.reload();
                }
            }, 300);
        }
    });

    connection.start().catch(function (err) {
        console.warn("SignalR:", err.toString());
    });
})();
