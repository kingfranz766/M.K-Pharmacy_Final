document.addEventListener("DOMContentLoaded", function () {
    const alerts = document.querySelectorAll(".alert-auto");

    alerts.forEach(alert => {
        setTimeout(() => {
            alert.classList.add("hide");
            setTimeout(() => alert.remove(), 500); // wait for animation before removing
        }, 2000); // 1 second visible
    });
});