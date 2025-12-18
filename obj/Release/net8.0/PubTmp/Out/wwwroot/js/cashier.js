document.addEventListener("DOMContentLoaded", function () {
    // ---------------- Global variables ----------------
    const users = window.cashierData.users;
    const salesByUser = window.cashierData.salesByUser;
    const cashierSearch = document.getElementById("cashierSearch");
    const cashierList = document.getElementById("cashierList");

    let filteredCashiers = [...users];
    let selectedCashier = null;

    // ---------------- Search function ----------------
    function filterCashiers(searchTerm) {
        const term = searchTerm.toLowerCase().trim();

        if (!term) {
            filteredCashiers = [...users];
        } else {
            filteredCashiers = users.filter(cashier => {
                const fullName = `${cashier.Firstname || ''} ${cashier.Lastname || ''}`.toLowerCase();
                const firstName = (cashier.Firstname || '').toLowerCase();
                const lastName = (cashier.Lastname || '').toLowerCase();
                const email = (cashier.Email || '').toLowerCase();
                const contact = (cashier.Contact || '').toLowerCase();
                const role = (cashier.Role || '').toLowerCase();

                return fullName.includes(term) ||
                    firstName.includes(term) ||
                    lastName.includes(term) ||
                    email.includes(term) ||
                    contact.includes(term) ||
                    role.includes(term);
            });
        }

        renderCashierList();

        if (filteredCashiers.length === 0 && term) {
            cashierList.innerHTML = `
                <div class="list-group-item text-center py-4">
                    <div class="text-muted">
                        <i class="fas fa-search mb-2" style="font-size: 2rem; opacity: 0.3;"></i>
                        <div>No cashiers found matching "${searchTerm}"</div>
                        <small>Try searching with different keywords</small>
                    </div>
                </div>
            `;
            clearCashierDetails();
        }
    }

    // ---------------- Clear cashier details ----------------
    function clearCashierDetails() {
        document.getElementById("cashierName").textContent = "No cashier selected";
        document.getElementById("cashierContact").textContent = "N/A";
        document.getElementById("cashierEmail").textContent = "N/A";
        document.getElementById("cashierRole").textContent = "-";
        document.getElementById("cashierLastLogin").textContent = "-";

        const tbody = document.getElementById("cashierActivity");
        tbody.innerHTML = '<tr><td colspan="5" class="text-center">No cashier selected</td></tr>';

        selectedCashier = null;
    }

    // ---------------- Render cashier list ----------------
    function renderCashierList() {
        cashierList.innerHTML = "";

        if (filteredCashiers.length === 0) {
            cashierList.classList.remove("has-items");
            cashierList.classList.add("empty");

            cashierList.innerHTML = `
            <div class="text-center text-muted py-4">
                <strong>No Cashiers Found.</strong><br />
                Let’s add your first cashier to get started!
            </div>
        `;

            clearCashierDetails();
            return;
        }

        cashierList.classList.remove("empty");
        cashierList.classList.add("has-items");

        filteredCashiers.forEach((cashier, index) => {
            const a = document.createElement("a");
            a.href = "#";
            a.className = "list-group-item list-group-item-action d-flex align-items-center justify-content-between cashier-item";
            a.dataset.id = cashier.Id;
            a.dataset.firstname = cashier.Firstname || '';
            a.dataset.lastname = cashier.Lastname || '';
            a.dataset.email = cashier.Email || '';
            a.dataset.contact = cashier.Contact || '';
            a.dataset.role = cashier.Role || '';

            const lastLoginDisplay = cashier.LastLoginAt
                ? new Date(cashier.LastLoginAt).toLocaleDateString('en-US', {
                    month: 'short',
                    day: '2-digit'
                })
                : "-";

            a.innerHTML = `
            <div>
                <div class="fw-semibold">${cashier.Firstname || ''} ${cashier.Lastname || ''}</div>
                <div class="text-muted small">${cashier.Contact || 'No contact'}</div>
            </div>
            <span class="text-muted small">${lastLoginDisplay}</span>
        `;

            a.addEventListener("click", (e) => {
                e.preventDefault();
                selectCashier(cashier, a);
            });

            cashierList.appendChild(a);

            if (index === 0 && !selectedCashier) {
                selectCashier(cashier, a);
            } else if (selectedCashier && cashier.Id === selectedCashier.Id) {
                selectCashier(cashier, a);
            }
        });
    }

    // ---------------- Select cashier ----------------
    function selectCashier(cashier, element) {
        // Remove active class from all items
        document.querySelectorAll(".cashier-item").forEach(el => el.classList.remove("active"));

        // Add active class to selected item
        if (element) {
            element.classList.add("active");
        }

        selectedCashier = cashier;

        // Update cashier details
        document.getElementById("cashierName").textContent = `${cashier.Firstname || ''} ${cashier.Lastname || ''}`.trim() || 'Unknown';
        document.getElementById("cashierContact").textContent = cashier.Contact || "N/A";
        document.getElementById("cashierEmail").textContent = cashier.Email || "N/A";
        document.getElementById("cashierRole").textContent = cashier.Role || "-";

        // Format last login date
        const lastLoginText = cashier.LastLoginAt
            ? new Date(cashier.LastLoginAt + (cashier.LastLoginAt.includes('Z') ? '' : 'Z')).toLocaleString('en-US', {
                month: 'short',
                day: '2-digit',
                year: 'numeric',
                hour: '2-digit',
                minute: '2-digit'
            })
            : "-";
        document.getElementById("cashierLastLogin").textContent = lastLoginText;

        // Update sales activity
        updateCashierActivity(cashier.Id);
    }

    // ---------------- Update cashier activity ----------------
    function updateCashierActivity(cashierId) {
        const tbody = document.getElementById("cashierActivity");
        tbody.innerHTML = "";

        const cashierSales = salesByUser[cashierId] || [];

        if (cashierSales.length > 0) {
            // Sort by date (most recent first) and limit to recent sales
            const recentSales = cashierSales
                .sort((a, b) => new Date(b.Date) - new Date(a.Date))
                .slice(0, 10); // Show only last 10 sales

            recentSales.forEach(sale => {
                const tr = document.createElement("tr");

                const saleDate = new Date(sale.Date);
                const formattedDate = isNaN(saleDate)
                    ? "-"
                    : saleDate.toLocaleDateString('en-US', {
                        month: '2-digit',
                        day: '2-digit',
                        year: 'numeric'
                    });

                const price = !isNaN(sale.Price) ? parseFloat(sale.Price) : 0;
                const quantity = !isNaN(sale.Quantity) ? parseInt(sale.Quantity) : 0;
                const total = !isNaN(sale.Total) ? parseFloat(sale.Total) : (price * quantity);

                tr.innerHTML = `
                    <td>${formattedDate}</td>
                    <td>${sale.ProductName || 'Unknown Product'}</td>
                    <td class="text-end">${quantity}</td>
                    <td class="text-end">₱${price.toFixed(2)}</td>
                    <td class="text-end"><strong>₱${total.toFixed(2)}</strong></td>
                `;

                tbody.appendChild(tr);
            });
        } else {
            tbody.innerHTML = `
                <tr>
                    <td colspan="5" class="text-center text-muted">
                        <div class="py-3">
                            <i class="fas fa-receipt mb-2" style="font-size: 1.5rem; opacity: 0.3;"></i>
                            <div>No sales records found</div>
                            <small>This cashier hasn't made any sales yet</small>
                        </div>
                    </td>
                </tr>
            `;
        }
    }

    // ---------------- Search event listeners ----------------
    if (cashierSearch) {
        // Real-time search as user types
        cashierSearch.addEventListener("input", (e) => {
            filterCashiers(e.target.value);
        });

        // Handle search on Enter key
        cashierSearch.addEventListener("keydown", (e) => {
            if (e.key === "Enter") {
                e.preventDefault();
                filterCashiers(e.target.value);
            }
        });

        // Clear search functionality
        cashierSearch.addEventListener("search", (e) => {
            // This event fires when the user clears the search input (X button)
            if (e.target.value === "") {
                filterCashiers("");
            }
        });
    }

    renderCashierList();

    if (filteredCashiers.length > 0 && !selectedCashier) {
        const firstCashierElement = cashierList.querySelector(".cashier-item");
        if (firstCashierElement) {
            selectCashier(filteredCashiers[0], firstCashierElement);
        }
    }
});