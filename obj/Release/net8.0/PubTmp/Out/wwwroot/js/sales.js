document.addEventListener("DOMContentLoaded", () => {
    // ---------------- Pricing Table Pagination ----------------
    const pricingTableBody = document.querySelector("#pricingTableBody");
    const pricingPagination = document.querySelector("#pricingPagination");
    const pricingRowsPerPage = 10;

    if (pricingTableBody && pricingPagination) {
        const rows = Array.from(pricingTableBody.querySelectorAll("tr"));
        const currentPricingPage = { value: 1 };
        const totalPricingPages = Math.ceil(rows.length / pricingRowsPerPage);

        function renderPricingPage(page) {
            currentPricingPage.value = page;
            rows.forEach((row, i) => {
                row.style.display =
                    i >= (page - 1) * pricingRowsPerPage && i < page * pricingRowsPerPage
                        ? ""
                        : "none";
            });
            renderPagination(pricingPagination, totalPricingPages, currentPricingPage, renderPricingPage);
        }

        if (rows.length > 0) renderPricingPage(1);
    }

    // ---------------- Edit Price Modal ----------------
    const editButtons = document.querySelectorAll(".btn-edit-price");
    editButtons.forEach(btn => {
        btn.addEventListener("click", () => {
            document.querySelector('input[name="EditedProduct.Id"]').value = btn.dataset.id;
            document.getElementById("editProductName").value = btn.dataset.name;
            document.getElementById("editCostPrice").value = "₱ " + parseFloat(btn.dataset.cost).toFixed(2);
            document.getElementById("editCurrentPrice").value = "₱ " + parseFloat(btn.dataset.current).toFixed(2);
            document.querySelector('input[name="EditedProduct.SellingPrice"]').value = btn.dataset.current;

            const storeInput = document.querySelector('input[name="EditedProduct.StoreId"]');
            if (storeInput) storeInput.value = btn.dataset.store;
        });
    });

    // ---------------- Row Hover Effect ----------------
    const tableRows = document.querySelectorAll("tbody tr");
    tableRows.forEach(row => {
        row.addEventListener("mouseenter", () => row.style.backgroundColor = "#f8f9fa");
        row.addEventListener("mouseleave", () => row.style.backgroundColor = "");
    });

    // ---------------- Sales Table Pagination ----------------
    const salesTableBody = document.getElementById("salesTableBody");
    const salesPagination = document.getElementById("salesPagination");
    const salesRowsPerPage = 5;

    if (salesTableBody && salesPagination) {
        const rows = Array.from(salesTableBody.querySelectorAll("tr"));
        const currentSalesPage = { value: 1 };
        const totalSalesPages = Math.ceil(rows.length / salesRowsPerPage);

        function renderSalesPage(page) {
            currentSalesPage.value = page;
            rows.forEach((row, i) => {
                row.style.display =
                    i >= (page - 1) * salesRowsPerPage && i < page * salesRowsPerPage
                        ? ""
                        : "none";
            });
            renderPagination(salesPagination, totalSalesPages, currentSalesPage, renderSalesPage);
        }

        if (rows.length > 0) renderSalesPage(1);
    }

    // ---------------- Reusable Pagination Renderer ----------------
    function renderPagination(container, totalPages, stateVar, renderPageFunc, windowSize = 5) {
        container.innerHTML = "";

        // Prev button
        const prevLi = document.createElement("li");
        prevLi.className = `page-item ${stateVar.value === 1 ? "disabled" : ""}`;
        prevLi.innerHTML = `<a class="page-link" href="#">Prev</a>`;
        prevLi.addEventListener("click", e => {
            e.preventDefault();
            if (stateVar.value > 1) renderPageFunc(stateVar.value - 1);
        });
        container.appendChild(prevLi);

        // Determine window of pages
        let startPage = Math.floor((stateVar.value - 1) / windowSize) * windowSize + 1;
        let endPage = Math.min(startPage + windowSize - 1, totalPages);

        // Page numbers
        for (let i = startPage; i <= endPage; i++) {
            const li = document.createElement("li");
            li.className = `page-item ${i === stateVar.value ? "active" : ""}`;
            li.innerHTML = `<a class="page-link" href="#">${i}</a>`;
            li.addEventListener("click", e => {
                e.preventDefault();
                stateVar.value = i;
                renderPageFunc(stateVar.value);
            });
            container.appendChild(li);
        }

        // Next button
        const nextLi = document.createElement("li");
        nextLi.className = `page-item ${stateVar.value === totalPages ? "disabled" : ""}`;
        nextLi.innerHTML = `<a class="page-link" href="#">Next</a>`;
        nextLi.addEventListener("click", e => {
            e.preventDefault();
            if (stateVar.value < totalPages) renderPageFunc(stateVar.value + 1);
        });
        container.appendChild(nextLi);
    }

    // ---------------- Customer Type Chart ----------------
    const customerTypeEl = document.getElementById('customerType');
    if (customerTypeEl && window.Chart) {
        const customerData = window.customerTypeStats.map(d => d.value);
        const total = customerData.reduce((a, b) => a + b, 0);

        const labelsWithPercentages = window.customerTypeStats.map(d => {
            const percentage = total > 0 ? ((d.value / total) * 100).toFixed(1) : 0;
            return `${d.label} (${percentage}%)`;
        });

        new Chart(customerTypeEl, {
            type: 'doughnut',
            data: {
                labels: labelsWithPercentages,
                datasets: [{
                    data: customerData,
                    backgroundColor: window.customerTypeStats.map(s => {
                        const label = s.label.toLowerCase();
                        if (label.includes('pwd')) return '#0d8a72';   // Dark Teal
                        if (label.includes('senior')) return '#20c997'; // Bright Green
                        return '#6c757d';                               // Gray (Regular)
                    }),
                    borderWidth: 0
                }]
            },
            options: {
                responsive: true,
                maintainAspectRatio: false,
                cutout: '70%',
                plugins: {
                    legend: { position: 'bottom' },
                    tooltip: {
                        callbacks: {
                            label: function (context) {
                                const label = window.customerTypeStats[context.dataIndex].label;
                                const value = context.parsed;
                                const percentage = total > 0 ? ((value / total) * 100).toFixed(1) : 0;
                                return `${label}: ${value} customers (${percentage}%)`;
                            }
                        }
                    }
                }
            }
        });
    }

});
