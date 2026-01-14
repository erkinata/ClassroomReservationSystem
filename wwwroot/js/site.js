document.addEventListener("DOMContentLoaded", function () {
    const toggleBtn = document.getElementById("toggle-theme");
    const themeLink = document.getElementById("theme-stylesheet");

    // Tercihi localStorage'tan yükle
    const savedTheme = localStorage.getItem("theme");
    if (savedTheme) {
        themeLink.href = savedTheme;
        toggleBtn.innerText = savedTheme.includes("darkly") ? "Light Mode" : "Dark Mode";
    }

    toggleBtn.addEventListener("click", function () {
        const isDark = themeLink.href.includes("darkly");

        if (isDark) {
            themeLink.href = "https://cdn.jsdelivr.net/npm/bootswatch@5.3.3/dist/united/bootstrap.min.css";
            toggleBtn.innerText = "Dark Mode";
            localStorage.setItem("theme", themeLink.href);
        } else {
            themeLink.href = "https://cdn.jsdelivr.net/npm/bootswatch@5.3.3/dist/darkly/bootstrap.min.css";
            toggleBtn.innerText = "Light Mode";
            localStorage.setItem("theme", themeLink.href);
        }
    });
});
