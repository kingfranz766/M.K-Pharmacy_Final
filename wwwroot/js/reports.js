document.addEventListener('DOMContentLoaded', () => {
    const cssVar = (name) => getComputedStyle(document.documentElement).getPropertyValue(name).trim();
    const green = cssVar('--cl-green') || '#2f7d5a';
    const orange = cssVar('--cl-orange') || '#f5b546';
    const gray = cssVar('--cl-light-gray') || '#c9d3cf';

    // ---------------- Sales Trend Chart ----------------
    const salesTrendEl = document.getElementById('salesTrend');
    if (salesTrendEl && window.Chart) {
        new Chart(salesTrendEl, {
            type: 'bar',
            data: {
                labels: window.salesTrendLabels, // dynamic labels
                datasets: [{
                    label: 'Sales',
                    data: window.salesTrendData,   // dynamic data
                    backgroundColor: green,
                    borderRadius: 6
                }]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                plugins: { legend: { display: false } },
                scales: {
                    x: { grid: { display: false } },
                    y: { beginAtZero: true }
                }
            }
        });
    }

    // ---------------- Category Mix Chart ----------------
    const categoryMixEl = document.getElementById('categoryMix');
    if (categoryMixEl && window.Chart) {
        // Calculate total and percentages
        const categoryData = window.categoryMixData.map(c => c.unitsSold);
        const total = categoryData.reduce((a, b) => a + b, 0);

        // Create labels with percentages
        const labelsWithPercentages = window.categoryMixData.map((c, index) => {
            const percentage = total > 0 ? ((c.unitsSold / total) * 100).toFixed(1) : 0;
            return `${c.categoryName} (${percentage}%)`;
        });

        const totalCenterText = {
            id: 'totalCenterText',
            beforeDraw(chart) {
                const { ctx, chartArea: { left, right, top, bottom } } = chart;
                ctx.save();

                const total = chart.data.datasets[0].data.reduce((a, b) => a + b, 0);
                const formattedTotal = total.toLocaleString();

                const centerX = (left + right) / 2;
                const centerY = (top + bottom) / 2;

                ctx.font = 'bold 20px sans-serif';
                ctx.fillStyle = '#333';
                ctx.textAlign = 'center';
                ctx.textBaseline = 'middle';
                ctx.fillText(formattedTotal, centerX, centerY - 8);

                ctx.font = '14px sans-serif';
                ctx.fillStyle = '#888';
                ctx.fillText("Total", centerX, centerY + 14);

                ctx.restore();
            }
        };

        new Chart(categoryMixEl, {
            type: 'doughnut',
            data: {
                labels: labelsWithPercentages,
                datasets: [{
                    data: categoryData,
                    backgroundColor: [green, orange, gray, '#9fb7ad', '#f28b82', '#aecbfa'],
                    borderWidth: 0
                }]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                plugins: {
                    legend: {
                        position: 'bottom',
                        labels: {
                            padding: 15,
                            font: {
                                size: 12
                            }
                        }
                    },
                    tooltip: {
                        callbacks: {
                            label: function (context) {
                                const label = window.categoryMixData[context.dataIndex].categoryName;
                                const value = context.parsed;
                                const percentage = total > 0 ? ((value / total) * 100).toFixed(1) : 0;
                                return `${label}: ${value.toLocaleString()} units (${percentage}%)`;
                            }
                        }
                    }
                },
                cutout: '60%'
            },
            plugins: [totalCenterText]
        });
    }

    // ---------------- Low Stock Pagination ----------------
    const lowStockTableBody = document.getElementById("lowStockTableBody");
    const lowStockPagination = document.getElementById("lowStockPagination");
    const lowStockRowsPerPage = 5;

    if (lowStockTableBody && lowStockPagination) {
        const allLowStockRows = Array.from(lowStockTableBody.querySelectorAll("tr"));
        const currentLowStockPage = { value: 1 };

        function renderLowStockPage(page) {
            currentLowStockPage.value = page;
            const start = (page - 1) * lowStockRowsPerPage;
            const end = start + lowStockRowsPerPage;

            allLowStockRows.forEach((row, i) => {
                row.style.display = i >= start && i < end ? "" : "none";
            });

            renderPagination(lowStockPagination, Math.ceil(allLowStockRows.length / lowStockRowsPerPage), currentLowStockPage, renderLowStockPage);
        }

        if (allLowStockRows.length > 0) renderLowStockPage(1);
    }

    // ---------------- Payment Methods Chart ----------------
    const paymentMethodsEl = document.getElementById('paymentMethods');
    if (paymentMethodsEl && window.Chart) {
        const paymentData = window.paymentMethodStats.map(d => d.value);
        const total = paymentData.reduce((a, b) => a + b, 0);

        const labelsWithPercentages = window.paymentMethodStats.map(d => {
            const percentage = total > 0 ? ((d.value / total) * 100).toFixed(1) : 0;
            return `${d.label} (${percentage}%)`;
        });

        new Chart(paymentMethodsEl, {
            type: 'pie',
            data: {
                labels: labelsWithPercentages,
                datasets: [{
                    data: paymentData,
                    backgroundColor: window.paymentMethodStats.map(s => {
                        const label = s.label.toLowerCase();
                        if (label.includes('gcash')) return '#4C8BF5'; // GCash Blue
                        if (label.includes('cash')) return green;  // Cash Green
                        return '#6c757d';                              // Default
                    }),
                    borderWidth: 1
                }]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                plugins: {
                    legend: { position: 'bottom' },
                    tooltip: {
                        callbacks: {
                            label: function (context) {
                                const label = window.paymentMethodStats[context.dataIndex].label;
                                const value = context.parsed;
                                const percentage = total > 0 ? ((value / total) * 100).toFixed(1) : 0;
                                return `${label}: ₱${value.toLocaleString()} (${percentage}%)`;
                            }
                        }
                    }
                }
            }
        });
    }



    // ---------------- Expiring Batches Pagination ----------------
    const expiringTableBody = document.getElementById('expiringBatchesTableBody');
    const expiringPagination = document.getElementById('expiringPagination');
    if (expiringTableBody && expiringPagination) {
        const rows = Array.from(expiringTableBody.querySelectorAll('tr'));
        const currentPage = { value: 1 };
        const rowsPerPage = 5;

        function renderExpiringPage(page) {
            currentPage.value = page;
            const start = (page - 1) * rowsPerPage;
            const end = start + rowsPerPage;
            rows.forEach((row, i) => {
                row.style.display = i >= start && i < end ? '' : 'none';
            });
            renderPagination(expiringPagination, Math.ceil(rows.length / rowsPerPage), currentPage, renderExpiringPage);
        }
        if (rows.length > 0) renderExpiringPage(1);
    }
    
    // ---------------- Reusable Pagination Renderer ----------------
    function renderPagination(container, totalPages, stateVar, renderPageFunc) {
        container.innerHTML = "";

        const prevLi = document.createElement("li");
        prevLi.className = `page-item ${stateVar.value === 1 ? "disabled" : ""}`;
        prevLi.innerHTML = `<a class="page-link" href="#">Prev</a>`;
        prevLi.addEventListener("click", e => {
            e.preventDefault();
            if (stateVar.value > 1) renderPageFunc(stateVar.value - 1);
        });
        container.appendChild(prevLi);

        for (let i = 1; i <= totalPages; i++) {
            const li = document.createElement("li");
            li.className = `page-item ${i === stateVar.value ? "active" : ""}`;
            li.innerHTML = `<a class="page-link" href="#">${i}</a>`;
            li.addEventListener("click", e => {
                e.preventDefault();
                renderPageFunc(i);
            });
            container.appendChild(li);
        }

        const nextLi = document.createElement("li");
        nextLi.className = `page-item ${stateVar.value === totalPages ? "disabled" : ""}`;
        nextLi.innerHTML = `<a class="page-link" href="#">Next</a>`;
        nextLi.addEventListener("click", e => {
            e.preventDefault();
            if (stateVar.value < totalPages) renderPageFunc(stateVar.value + 1);
        });
        container.appendChild(nextLi);
    }
});

