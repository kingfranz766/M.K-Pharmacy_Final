document.addEventListener('DOMContentLoaded', function () {
    console.log('Finance.js loaded');
    console.log('Selected Range:', selectedRange);
    console.log('Revenue Expense Data:', revenueExpenseData);
    console.log('Expense Breakdown Data:', expenseBreakdownData);

    // Check if Chart.js is available
    if (typeof Chart === 'undefined') {
        console.error('Chart.js is not loaded!');
        return;
    }

    const cssVar = (name, fallback) => {
        const value = getComputedStyle(document.documentElement).getPropertyValue(name).trim();
        return value || fallback;
    };

    const defaultColors = [
        cssVar('--cl-blue', '#2a7fff'),
        cssVar('--cl-green', '#2f7d5a'),
        cssVar('--cl-orange', '#f5b546'),
        cssVar('--cl-red', '#e74c3c'),
        cssVar('--cl-purple', '#9b59b6')
    ];

    // --- Expense Form Confirmation Handling ---
    const addExpenseForm = document.querySelector('#addExpenseModal form');
    if (addExpenseForm) {
        console.log('Found expense form, adding confirmation handler');

        addExpenseForm.addEventListener('submit', function (e) {
            e.preventDefault();

            const category = document.querySelector('#NewExpense_Category').value;
            const amount = document.querySelector('#NewExpense_Amount').value;
            const date = document.querySelector('#NewExpense_Date').value;

            // Validate inputs
            if (!category || !amount || !date) {
                alert('Please fill in all required fields');
                return;
            }

            if (parseFloat(amount) <= 0) {
                alert('Amount must be greater than zero');
                return;
            }

            // Show confirmation dialog
            showConfirmationDialog(category, amount, date, function (confirmed) {
                if (confirmed) {
                    submitExpenseForm(addExpenseForm);
                }
            });
        });
    }

    // --- Revenue vs Expenses Line Chart ---
    const revenueExpenseEl = document.getElementById('revenueExpenseChart');
    if (revenueExpenseEl) {
        console.log('Found revenue expense chart element');
        console.log('Revenue Expense Data:', revenueExpenseData);

        // Validate data structure
        if (revenueExpenseData && Array.isArray(revenueExpenseData) && revenueExpenseData.length > 0) {
            console.log('First data point:', revenueExpenseData[0]);
            // FIXED: Use lowercase property names as serialized by ASP.NET Core
            console.log('Labels:', revenueExpenseData.map(p => p.period));
            console.log('Revenue values:', revenueExpenseData.map(p => p.revenue));
            console.log('Expense values:', revenueExpenseData.map(p => p.expenses));

            try {
                // FIXED: Use lowercase property names
                const revenueValues = revenueExpenseData.map(p => Number(p.revenue) || 0);
                const expenseValues = revenueExpenseData.map(p => Number(p.expenses) || 0);

                // Configure chart based on selected range
                const chartConfig = getChartConfig(selectedRange);

                new Chart(revenueExpenseEl, {
                    type: 'line',
                    data: {
                        labels: revenueExpenseData.map(p => p.period), // FIXED: lowercase
                        datasets: [
                            {
                                label: 'Sales',
                                data: revenueValues,
                                borderColor: defaultColors[0],
                                backgroundColor: 'rgba(42,127,255,.1)',
                                fill: true,
                                tension: 0.3,
                                pointRadius: 4,
                                pointBackgroundColor: defaultColors[0]
                            },
                            {
                                label: 'Expenses',
                                data: expenseValues,
                                borderColor: defaultColors[2],
                                backgroundColor: 'rgba(245,181,70,.1)',
                                fill: true,
                                tension: 0.3,
                                pointRadius: 4,
                                pointBackgroundColor: defaultColors[2]
                            }
                        ]
                    },
                    options: {
                        responsive: true,
                        maintainAspectRatio: false,
                        plugins: {
                            legend: {
                                display: true,
                                position: 'top'
                            },
                            tooltip: {
                                mode: 'index',
                                intersect: false,
                                callbacks: {
                                    label: function (context) {
                                        return context.dataset.label + ': ₱ ' + context.parsed.y.toLocaleString('en-PH');
                                    }
                                }
                            }
                        },
                        scales: {
                            x: {
                                grid: { display: false },
                                ticks: {
                                    maxRotation: chartConfig.maxRotation,
                                    minRotation: chartConfig.minRotation
                                }
                            },
                            y: {
                                beginAtZero: true,
                                ticks: {
                                    callback: function (value) {
                                        return '₱ ' + value.toLocaleString('en-PH');
                                    }
                                }
                            }
                        },
                        interaction: {
                            mode: 'nearest',
                            axis: 'x',
                            intersect: false
                        }
                    }
                });
                console.log('Revenue expense chart created successfully');
            } catch (error) {
                console.error('Error creating revenue expense chart:', error);
                // Display error message
                revenueExpenseEl.innerHTML = '<div class="text-center p-3 text-danger">Error creating chart: ' + error.message + '</div>';
            }
        } else {
            console.warn('No revenue expense data available or invalid data format');
            revenueExpenseEl.innerHTML = '<div class="text-center p-3 text-muted">No chart data available for this period</div>';
        }
    }

    // Get chart configuration based on selected range
    function getChartConfig(range) {
        switch (range) {
            case 'month':
                return {
                    maxRotation: 45,
                    minRotation: 0
                };
            case 'quarter':
                return {
                    maxRotation: 0,
                    minRotation: 0
                };
            case 'year':
                return {
                    maxRotation: 45,
                    minRotation: 0
                };
            default:
                return {
                    maxRotation: 45,
                    minRotation: 0
                };
        }
    }

    // --- Expense Breakdown Donut Chart ---
    const expEl = document.getElementById('expenseChart');
    if (expEl) {
        console.log('Found expense chart element');

        if (expenseBreakdownData && expenseBreakdownData.length > 0) {
            try {
                // FIXED: Use lowercase property names
                const amounts = expenseBreakdownData.map(e => Number(e.amount) || 0);
                const total = amounts.reduce((sum, val) => sum + val, 0);

                // Only create chart if there's data
                if (total > 0) {
                    const colors = expenseBreakdownData.map((_, i) => defaultColors[i % defaultColors.length]);

                    const expenseChart = new Chart(expEl, {
                        type: 'doughnut',
                        data: {
                            labels: expenseBreakdownData.map(e => e.category), // FIXED: lowercase
                            datasets: [{
                                data: amounts,
                                backgroundColor: colors,
                                borderWidth: 2,
                                borderColor: '#fff'
                            }]
                        },
                        options: {
                            responsive: true,
                            maintainAspectRatio: false,
                            plugins: {
                                legend: { display: false },
                                tooltip: {
                                    callbacks: {
                                        label: function (context) {
                                            const label = context.label || '';
                                            const value = context.parsed || 0;
                                            const percentage = ((value / total) * 100).toFixed(1);
                                            return `${label}: ₱${value.toLocaleString('en-PH')} (${percentage}%)`;
                                        }
                                    }
                                }
                            },
                            cutout: '65%',
                            animation: {
                                animateScale: true,
                                animateRotate: true
                            }
                        }
                    });

                    // Add center text
                    addCenterText(total);
                    console.log('Expense chart created successfully');
                } else {
                    expEl.innerHTML = '<div class="text-center p-3 text-muted">No expense data available for this period</div>';
                }
            } catch (error) {
                console.error('Error creating expense chart:', error);
                expEl.innerHTML = '<div class="text-center p-3 text-danger">Error creating expense chart: ' + error.message + '</div>';
            }
        } else {
            console.warn('No expense breakdown data available');
            expEl.innerHTML = '<div class="text-center p-3 text-muted">No expense data available for this period</div>';
        }
    }

    function addCenterText(total) {
        const container = document.getElementById('expenseDonutContainer');
        if (!container) return;

        // Remove existing center text
        const existingText = container.querySelector('.chart-center-text');
        if (existingText) existingText.remove();

        const centerText = document.createElement('div');
        centerText.className = 'chart-center-text';
        centerText.style.position = 'absolute';
        centerText.style.top = '50%';
        centerText.style.left = '50%';
        centerText.style.transform = 'translate(-50%, -50%)';
        centerText.style.textAlign = 'center';
        centerText.style.pointerEvents = 'none';
        centerText.innerHTML = `
            <div style="font-size:1.3rem;font-weight:700;color:#212529;">₱ ${total.toLocaleString('en-PH')}</div>
            <div style="font-size:0.8rem;color:#6c757d;">Total</div>
        `;

        container.appendChild(centerText);
    }

    // --- Tax Monthly/Yearly Toggle ---
    const monthlyTaxBtn = document.getElementById('monthlyTax');
    const yearlyTaxBtn = document.getElementById('yearlyTax');
    const monthlyTaxHistory = document.getElementById('monthlyTaxHistory');
    const yearlyTaxHistory = document.getElementById('yearlyTaxHistory');

    if (monthlyTaxBtn && yearlyTaxBtn && monthlyTaxHistory && yearlyTaxHistory) {
        monthlyTaxBtn.addEventListener('click', function () {
            monthlyTaxBtn.classList.add('active');
            yearlyTaxBtn.classList.remove('active');
            monthlyTaxHistory.style.display = 'block';
            yearlyTaxHistory.style.display = 'none';
        });

        yearlyTaxBtn.addEventListener('click', function () {
            yearlyTaxBtn.classList.add('active');
            monthlyTaxBtn.classList.remove('active');
            yearlyTaxHistory.style.display = 'block';
            monthlyTaxHistory.style.display = 'none';
        });
    }

    const rangeSelect = document.querySelector('select[name="range"]');
    if (rangeSelect) {
        rangeSelect.addEventListener('change', function () {
            console.log('Range changed to:', this.value);
        });
    }
});

// Function to show confirmation dialog
function showConfirmationDialog(category, amount, date, callback) {
    console.log('Showing confirmation dialog');

    // Format date for display
    const formattedDate = new Date(date).toLocaleDateString('en-PH', {
        year: 'numeric',
        month: 'long',
        day: 'numeric'
    });

    // Format amount for display
    const formattedAmount = parseFloat(amount).toLocaleString('en-PH', {
        minimumFractionDigits: 2,
        maximumFractionDigits: 2
    });

    // Create modal for confirmation
    const confirmationModal = `
        <div class="modal fade" id="confirmExpenseModal" tabindex="-1" aria-hidden="true">
            <div class="modal-dialog modal-dialog-centered">
                <div class="modal-content">
                    <div class="modal-header">
                        <h5 class="modal-title text-primary">
                            <i class="fas fa-exclamation-triangle me-2"></i>
                            Confirm Expense
                        </h5>
                        <button type="button" class="btn-close" data-bs-dismiss="modal" aria-label="Close"></button>
                    </div>
                    <div class="modal-body">
                        <div class="alert alert-warning mb-3">
                            <i class="fas fa-info-circle me-2"></i>
                            Please review the expense details before proceeding:
                        </div>
                        
                        <div class="card border-0 bg-light mb-3">
                            <div class="card-body">
                                <div class="row mb-2">
                                    <div class="col-5 fw-bold">Category:</div>
                                    <div class="col-7">${category}</div>
                                </div>
                                <div class="row mb-2">
                                    <div class="col-5 fw-bold">Amount:</div>
                                    <div class="col-7 text-danger fw-bold">₱ ${formattedAmount}</div>
                                </div>
                                <div class="row">
                                    <div class="col-5 fw-bold">Date:</div>
                                    <div class="col-7">${formattedDate}</div>
                                </div>
                            </div>
                        </div>
                        
                        <p class="mb-0 text-muted small">
                            <i class="fas fa-lightbulb me-1"></i>
                            This action cannot be undone. The expense will be recorded immediately.
                        </p>
                    </div>
                    <div class="modal-footer">
                        <button type="button" class="btn btn-outline-secondary" data-bs-dismiss="modal">
                            <i class="fas fa-times me-1"></i>
                            Cancel
                        </button>
                        <button type="button" class="btn btn-success" id="confirmSaveBtn">
                            <i class="fas fa-check me-1"></i>
                            Yes, Save Expense
                        </button>
                    </div>
                </div>
            </div>
        </div>
    `;

    // Remove existing modal if any
    const existingModal = document.getElementById('confirmExpenseModal');
    if (existingModal) {
        existingModal.remove();
    }

    // Add modal to body
    document.body.insertAdjacentHTML('beforeend', confirmationModal);

    // Show modal
    const modalElement = document.getElementById('confirmExpenseModal');
    const confirmModal = new bootstrap.Modal(modalElement);
    confirmModal.show();

    // Handle confirm button click
    document.getElementById('confirmSaveBtn').addEventListener('click', function () {
        console.log('User confirmed expense submission');
        confirmModal.hide();
        setTimeout(() => callback(true), 300); // Small delay for modal animation
    });

    // Handle modal hidden event
    modalElement.addEventListener('hidden.bs.modal', function () {
        console.log('Confirmation modal closed without confirmation');
        this.remove();
        callback(false);
    });
}

// Function to submit expense form via AJAX
function submitExpenseForm(form) {
    console.log('Submitting expense form via AJAX');

    const submitBtn = form.querySelector('button[type="submit"]');
    const originalText = submitBtn.innerHTML;

    // Disable button and show loading
    submitBtn.disabled = true;
    submitBtn.innerHTML = '<i class="fas fa-spinner fa-spin me-2"></i>Saving...';

    // Collect form data
    const formData = new FormData(form);

    // Send AJAX request
    fetch(form.action, {
        method: 'POST',
        body: formData,
        headers: {
            'X-Requested-With': 'XMLHttpRequest',
            'Accept': 'application/json'
        }
    })
        .then(response => {
            if (!response.ok) {
                throw new Error(`HTTP error! status: ${response.status}`);
            }
            return response.json();
        })
        .then(data => {
            console.log('Server response:', data);

            if (data.success) {
                // Close the modal
                const expenseModalEl = document.getElementById('addExpenseModal');
                if (expenseModalEl) {
                    const expenseModal = bootstrap.Modal.getInstance(expenseModalEl);
                    if (expenseModal) {
                        expenseModal.hide();
                    }
                }

                // Reset form
                form.reset();

                // Store success message in sessionStorage to be displayed after page reload
                sessionStorage.setItem('expenseSuccessMessage', data.message || 'Expense added successfully!');

                // Reload page to show updated data and TempData messages
                setTimeout(() => {
                    console.log('Reloading page to show updated data and TempData messages');
                    window.location.reload();
                }, 500);
            } else {
                // Show error using alert (temporary)
                alert(data.message || 'Failed to add expense.');
                submitBtn.innerHTML = originalText;
                submitBtn.disabled = false;
            }
        })
        .catch(error => {
            console.error('AJAX Error:', error);
            alert('An error occurred while saving the expense. Please try again.');
            submitBtn.innerHTML = originalText;
            submitBtn.disabled = false;
        });
}