document.addEventListener("DOMContentLoaded", () => {
  const cssVar = (name) =>
    getComputedStyle(document.documentElement).getPropertyValue(name).trim();
  const blue = cssVar("--cl-blue") || "#4C8BF5";
  const green = cssVar("--cl-green") || "#2F7D5A";

  let paymentChart;
  let salesChart;
  let categoryChart;

  function initializeCharts() {
    const paymentCtx = document.getElementById("paymentChart");
    if (paymentCtx && window.Chart) {
      paymentChart = new Chart(paymentCtx, {
        type: "doughnut",
        data: {
          labels: ["Cash", "Gcash"],
          datasets: [
            {
              data: currentPaymentData,
              backgroundColor: [green, blue],
              borderWidth: 0,
            },
          ],
        },
        options: {
          responsive: true,
          maintainAspectRatio: false,
          cutout: "70%",
          plugins: {
            legend: { display: false },
            tooltip: { enabled: true },
          },
        },
      });
    }

    const categoryCtx = document.getElementById("categoryChart");
    if (categoryCtx && window.Chart) {
      categoryChart = new Chart(categoryCtx, {
        type: "doughnut",
        data: {
          labels: [],
          datasets: [
            {
              data: [],
              backgroundColor: [
                blue,
                green,
                "#FFCE56",
                "#EF5350",
                "#AB47BC",
                "#8D6E63",
              ],
              borderWidth: 0,
            },
          ],
        },
        options: {
          responsive: true,
          maintainAspectRatio: false,
          cutout: "60%",
          plugins: {
            legend: { position: "right" },
            tooltip: {
              callbacks: {
                label: function (context) {
                  let label = context.label || "";
                  if (label) {
                    label += ": ";
                  }
                  if (context.parsed !== null) {
                    label += "₱ " + context.parsed.toLocaleString();
                  }
                  return label;
                },
              },
            },
          },
        },
      });
    }

    const salesCtx = document.getElementById("salesChart");
    if (salesCtx && window.Chart) {
      salesChart = new Chart(salesCtx, {
        type: "line",
        data: {
          labels: [],
          datasets: [
            {
              label: "Cash",
              data: [],
              borderColor: green,
              backgroundColor: green + "33",
              tension: 0.3,
              fill: true,
            },
            {
              label: "Gcash",
              data: [],
              borderColor: blue,
              backgroundColor: blue + "33",
              tension: 0.3,
              fill: true,
            },
          ],
        },
        options: {
          responsive: true,
          maintainAspectRatio: false,
          scales: {
            x: {
              title: {
                display: true,
                text: window.currentRange === "today" ? "Hour" : "Date",
              },
              grid: { display: false },
            },
            y: {
              beginAtZero: true,
              title: { display: true, text: "₱ Sales" },
              grid: { color: "rgba(0,0,0,0.1)" },
            },
          },
          plugins: {
            legend: { display: false },
            tooltip: {
              mode: "index",
              intersect: false,
              callbacks: {
                title: function (tooltipItems) {
                  if (window.currentRange === "today") {
                    return `Hour: ${tooltipItems[0].label}`;
                  }
                  return `Date: ${tooltipItems[0].label}`;
                },
              },
            },
          },
        },
      });
    }
  }

  function updateSalesChart() {
    if (!salesChart) {
      return;
    }

    if (!currentSalesData || currentSalesData.length === 0) {
      salesChart.data.labels = [];
      salesChart.data.datasets[0].data = [];
      salesChart.data.datasets[1].data = [];
      salesChart.update();
      return;
    }

    const labels = currentSalesData.map(
      (d) => d.dateLabel || d.DateLabel || ""
    );
    const cash = currentSalesData.map((d) => d.cash || d.Cash || 0);
    const digital = currentSalesData.map((d) => d.digital || d.Digital || 0);

    salesChart.data.labels = labels;
    salesChart.data.datasets[0].data = cash;
    salesChart.data.datasets[1].data = digital;

    // Update X-axis title based on range
    const isToday = window.currentRange === "today";
    salesChart.options.scales.x.title.text = isToday ? "Hour" : "Date";

    salesChart.update();
  }

  function addCenterText(container, text, subtitle) {
    const existingText = container.querySelector(".chart-center-text");
    if (existingText) existingText.remove();

    const centerText = document.createElement("div");
    centerText.className = "chart-center-text";
    centerText.style.position = "absolute";
    centerText.style.top = "50%";
    centerText.style.left = "50%";
    centerText.style.transform = "translate(-50%, -50%)";
    centerText.style.textAlign = "center";
    centerText.style.pointerEvents = "none";
    centerText.innerHTML = `<div style="font-size: 1.3rem; font-weight: 700; color: #212529;">${text}</div><div style="font-size: 0.8rem; color: #6c757d;">${
      subtitle || ""
    }</div>`;

    container.style.position = "relative";
    container.appendChild(centerText);
  }

  function updatePaymentChart() {
    if (!paymentChart) {
      return;
    }

    const total = currentPaymentData.reduce((a, b) => a + b, 0);

    paymentChart.data.datasets[0].data = currentPaymentData;
    paymentChart.update();

    addCenterText(
      paymentChart.canvas.parentElement,
      "₱ " + total.toLocaleString(),
      "Total"
    );

    const cashPct =
      total > 0 ? Math.round((currentPaymentData[0] / total) * 100) : 0;
    const digitalPct =
      total > 0 ? Math.round((currentPaymentData[1] / total) * 100) : 0;

    const cashLegend = document.querySelector("li:has(#legend-cash)");
    const digitalLegend = document.querySelector("li:has(#legend-digital)");

    if (cashLegend) {
      const span = cashLegend.querySelector("span");
      cashLegend.innerHTML = "";
      cashLegend.appendChild(span);
      cashLegend.appendChild(document.createTextNode(` Cash (${cashPct}%)`));
    }

    if (digitalLegend) {
      const span = digitalLegend.querySelector("span");
      digitalLegend.innerHTML = "";
      digitalLegend.appendChild(span);
      digitalLegend.appendChild(
        document.createTextNode(` Gcash (${digitalPct}%)`)
      );
    }
  }

  function updateCategoryChart() {
    if (!categoryChart) return;

    // Check if variable exists
    if (
      typeof currentCategoryData === "undefined" ||
      !currentCategoryData ||
      currentCategoryData.length === 0
    ) {
      categoryChart.data.labels = [];
      categoryChart.data.datasets[0].data = [];
      categoryChart.update();
      return;
    }

    const labels = currentCategoryData.map(
      (d) => d.CategoryName || d.categoryName
    );
    const data = currentCategoryData.map((d) => d.TotalSales || d.totalSales);

    // Calculate total for percentage
    const total = data.reduce((a, b) => a + b, 0);

    // Append percentage to labels
    const labelsWithPct = labels.map((label, index) => {
        const val = data[index];
        const pct = total > 0 ? ((val / total) * 100).toFixed(1) : 0;
        // Check if decimal is .0, if so remove it for cleaner look
        const pctString = pct.endsWith('.0') ? pct.slice(0, -2) : pct;
        return `${label} (${pctString}%)`;
    });

    categoryChart.data.labels = labelsWithPct;
    categoryChart.data.datasets[0].data = data;
    categoryChart.update();
  }

  // Initialize charts and update with current data
  initializeCharts();

  setTimeout(() => {
    updatePaymentChart();
    updateSalesChart();
    updateCategoryChart();
  }, 100);
});
