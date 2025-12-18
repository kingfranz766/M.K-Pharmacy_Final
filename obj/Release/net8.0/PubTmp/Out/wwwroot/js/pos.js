// POS System JavaScript - Complete with Transaction History & Receipt Functions (Tax-Free Version)

let selectedPaymentMethod = 'Cash';
let transactionHistory = [];
let notificationQueue = [];
let isShowingNotification = false;

document.addEventListener('DOMContentLoaded', function () {
    initializePOS();
    setupEventListeners();
    updateCartDisplay();

    // Check for payment returns from PayMongo - REMOVED

});

// ------------------------- Initialization -------------------------
function initializePOS() {
    selectPaymentMethod('Cash');
    setupPaymentButtons();
    loadCustomerInfo();

    // Test discount loading after a short delay
    setTimeout(() => {
        console.log('Initial discount load test:');
        console.log('currentDiscountPercentage:', currentDiscountPercentage);
        console.log('Input value:', document.getElementById('discountPercentage').value);
    }, 1000);

    // Initial validation check
    updateCustomerValidation();
}

// ------------------------- Validation Logic -------------------------
function updateCustomerValidation() {
    const customerNameInput = document.getElementById('customerName');
    const paymentMethod = selectedPaymentMethod;
    const customerType = document.querySelector('input[name="customerType"]:checked')?.value || 'Regular';
    
    // Logic: Required if GCash OR (PWD or Senior)
    const isRequired = (paymentMethod === 'GCash') || (customerType === 'PWD' || customerType === 'Senior');
    
    if (isRequired) {
        customerNameInput.setAttribute('required', 'true');
        customerNameInput.placeholder = "Customer Name (Required)";
        // Optional: specific styling
        customerNameInput.classList.add('border-primary');
    } else {
        customerNameInput.removeAttribute('required');
        customerNameInput.placeholder = "Customer Name (Optional)";
        customerNameInput.classList.remove('border-primary');
    }
}


// ------------------------- Payment Method -------------------------
function selectPaymentMethod(method) {
    selectedPaymentMethod = method;
    document.querySelectorAll('.payment-btn').forEach(btn => btn.classList.remove('active'));
    const selectedBtn = document.querySelector(`[data-payment="${method}"]`);
    if (selectedBtn) selectedBtn.classList.add('active');

    // Update validation when payment method changes
    updateCustomerValidation();

    if (document.getElementById('orderConfirmationModal').classList.contains('show')) {
        const cartData = window.currentCartData;
        if (cartData) {
            populateOrderConfirmation(cartData);
        }
    }
}

function setupPaymentButtons() {
    document.querySelectorAll('.payment-btn').forEach(btn => {
        btn.addEventListener('click', () => {
            selectPaymentMethod(btn.getAttribute('data-payment'));
        });
    });

    // Add listeners for Customer Type radio buttons
    document.querySelectorAll('input[name="customerType"]').forEach(radio => {
        radio.addEventListener('change', () => {
             updateCustomerValidation();
        });
    });
}

// ------------------------- Cart Management -------------------------
function addToCart(productId, buttonElement) {
    // Get the product card to check stock
    const productCard = buttonElement.closest('.product-card');
    const stockElement = productCard.querySelector('.product-stock');
    const stockText = stockElement.textContent || '';
    const stockMatch = stockText.match(/Stock:\s*(\d+)/);
    const maxStock = stockMatch ? parseInt(stockMatch[1]) : 0;

    fetchPost('/POS/AddToCart', { ProductId: productId, Quantity: 1 })
        .then(data => {
            if (data.success) {
                showToast('Product added to cart', 'success');
                updateCartDisplay(); // This will update all buttons
            } else {
                showToast(data.message || 'Failed to add product to cart', 'error');
            }
        });
}


function updateQuantity(productId, newQuantity) {
    if (newQuantity < 0) return;
    fetchPost('/POS/UpdateCartItem', { ProductId: productId, Quantity: newQuantity })
        .then(data => {
            if (data.success) updateCartDisplay();
            else showToast(data.message || 'Failed to update quantity', 'error');
        });
}

function removeFromCart(productId) {
    fetchPost('/POS/RemoveFromCart', { ProductId: productId })
        .then(data => {
            if (data.success) {
                showToast('Product removed from cart', 'success');
                updateCartDisplay(); // This will update all buttons
            } else {
                showToast(data.message || 'Failed to remove product', 'error');
            }
        });
}
function clearCart() {
    if (!confirm('Are you sure you want to clear the cart?')) return;

    fetchPost('/POS/ClearCart', {})
        .then(data => {
            if (data.success) {
                // ✅ USE THE SAME FUNCTION TO CLEAR CUSTOMER INFO AND DISCOUNT
                clearCustomerInfoAndDiscount();

                showToast('Cart cleared', 'success');
                updateCartDisplay(); // This will update all buttons
            } else {
                showToast(data.message || 'Failed to clear cart', 'error');
            }
        });
}

// ------------------------- Cart Display -------------------------
function updateCartDisplay() {
    fetch('/POS/GetCartJson')
        .then(res => res.json())
        .then(data => {
            if (data.success) {
                updateCartItems(data.cart.items || []);

                // Update discount from cart response - SILENTLY
                if (data.cart.discountPercentage > 0) {
                    currentDiscountPercentage = data.cart.discountPercentage;
                    const discountInput = document.getElementById('discountPercentage');
                    if (discountInput && discountInput.value !== currentDiscountPercentage.toString()) {
                        discountInput.value = currentDiscountPercentage;
                    }
                }

                updateCartSummaryWithDiscount(data.cart.subtotal || 0, data.cart.total || 0);
                updateProductCardButtons(data.cart.items || []);
            } else {
                showToast('Error loading cart data', 'error');
            }
        });
}

function updateProductCardButtons(cartItems) {
    // Create a map of product IDs to their quantity in cart
    const cartQuantityMap = {};
    cartItems.forEach(item => {
        cartQuantityMap[item.productId] = item.quantity;
    });

    // Update each product card
    document.querySelectorAll('.product-card').forEach(card => {
        const productId = card.getAttribute('data-product-id');
        const addButton = card.querySelector('.add-to-cart-btn');
        const stockElement = card.querySelector('.product-stock');

        if (!addButton || !stockElement) return;

        // Get original stock from the stock element
        const stockText = stockElement.textContent || '';
        const stockMatch = stockText.match(/Stock:\s*(\d+)/);
        const maxStock = stockMatch ? parseInt(stockMatch[1]) : 0;

        const cartQuantity = cartQuantityMap[productId] || 0;

        // Check if product is at max stock in cart
        if (cartQuantity >= maxStock && maxStock > 0) {
            // Disable button and change text to "Added"
            addButton.disabled = true;
            addButton.innerHTML = '<i class="fas fa-check"></i> Max';
            addButton.style.background = 'linear-gradient(135deg, #27ae60, #2ecc71)';
            addButton.style.cursor = 'default';

            // Update the onclick to prevent clicking
            addButton.onclick = null;
        } else {
            // Enable button
            addButton.disabled = false;
            addButton.innerHTML = '<i class="fas fa-plus"></i> Add';
            addButton.style.background = 'linear-gradient(135deg, #399c9e, #284d59)';
            addButton.style.cursor = 'pointer';

            // Restore the onclick handler
            addButton.onclick = (e) => addToCart(productId, e.currentTarget);
        }
    });
}

function updateCartItems(items) {
    const container = document.getElementById('cartItems');
    if (!items || items.length === 0) {
        container.innerHTML = ''; // Keep it clean as requested
        return;
    }

    const rows = items.map(item => `
        <div class="cart-item-row">
            <div class="item-name">
                <button class="remove-item-btn" onclick="removeFromCart(${item.productId})" title="Remove item">
                    <i class="fas fa-trash"></i>
                </button>
                <span class="item-text" title="${item.productName.replace(/"/g, '&quot;')}">${item.productName}</span>
            </div>
            <div class="item-qty">
                <div class="quantity-controls">
                    <button class="quantity-btn" onclick="decrementQuantity(${item.productId}, this)">
                        -
                    </button>
                    <input type="number" 
                           class="quantity-input" 
                           value="${item.quantity}" 
                           min="1" 
                           max="${item.quantityOnHand}"
                           data-product-id="${item.productId}"
                           onchange="updateQuantityFromInput(${item.productId}, this)"
                           onblur="validateQuantity(${item.productId}, this)"
                           onkeydown="handleQuantityKeydown(event, ${item.productId}, this)">
                    <button class="quantity-btn" onclick="incrementQuantity(${item.productId}, this)">
                        +
                    </button>
                </div>
                <div class="stock-info">
                    Max: ${item.quantityOnHand}
                </div>
            </div>
            <div class="item-price">₱${item.subtotal.toFixed(2)}</div>
        </div>
    `).join('');

    container.innerHTML = `<div class="cart-table-container"><div class="cart-table-header">
        <div class="header-name">Name</div>
        <div class="header-qty">Qty</div>
        <div class="header-price">Price</div>
    </div><div class="cart-table-body">${rows}</div></div>`;
}

function focusQuantityInput(productId) {
    const input = document.querySelector(`.quantity-input[data-product-id="${productId}"]`);
    if (input) {
        input.focus();
        input.select(); // Select all text for easy replacement
    }
}

function updateCartSummary(subtotal, total) {
    document.getElementById('subtotal').textContent = `₱${subtotal.toFixed(2)}`;
    document.getElementById('total').textContent = `₱${total.toFixed(2)}`;
}

// ------------------------- Order Confirmation -------------------------
let isCheckingOut = false; // Flag to prevent duplicate checkout attempts

function showOrderConfirmation() {
    // Prevent multiple simultaneous calls
    if (isCheckingOut) {
        return;
    }

    isCheckingOut = true;

    const cartItems = document.querySelectorAll('.cart-item-row');
    if (cartItems.length === 0) {
        showToast('Cart is empty. Please add items before proceeding.', 'warning');
        isCheckingOut = false;
        return;
    }

    // Make sure customer info is loaded
    loadCustomerInfo();

    // Validate Customer Name before proceeding
    const customerNameInput = document.getElementById('customerName');
    if (customerNameInput.hasAttribute('required') && !customerNameInput.value.trim()) {
        showToast('Customer Name is required for this Payment Method or Customer Type.', 'error');
        // Expand the Customer Info accordion if needed
        const collapseEl = document.getElementById('customerCollapse');
        if (collapseEl && !collapseEl.classList.contains('show')) {
            new bootstrap.Collapse(collapseEl, { show: true });
        }
        customerNameInput.focus();
        isCheckingOut = false;
        return;
    }


    const confirmBtn = document.getElementById('confirmBtn');
    const printBtn = document.getElementById('printBtn');
    if (confirmBtn) confirmBtn.style.display = 'inline-block';
    if (printBtn) printBtn.style.display = 'none';

    fetch('/POS/GetCartJson')
        .then(res => res.json())
        .then(data => {
            window.currentCartData = data;
            populateOrderConfirmation(data);
            const modal = new bootstrap.Modal(document.getElementById('orderConfirmationModal'));
            modal.show();

            document.getElementById('orderConfirmationModal').addEventListener('hidden.bs.modal', () => {
                document.getElementById('customerCash').value = '';
                document.getElementById('changeDisplay').style.display = 'none';
                // Reset the flag when modal is closed
                isCheckingOut = false;
            });

            // Reset flag after successful modal show
            setTimeout(() => {
                isCheckingOut = false;
            }, 1000);
        })
        .catch((error) => {
            console.error('Error loading order details:', error);
            showToast('Error loading order details', 'error');
            isCheckingOut = false;
        });
}

function populateOrderConfirmation(cartData) {
    const items = cartData.cart?.items || [];
    const subtotal = cartData.cart?.subtotal || 0;
    const discountAmount = subtotal * (currentDiscountPercentage / 100);
    const total = Math.max(0, subtotal - discountAmount);

    const orderItemsList = document.getElementById('orderItemsList');
    orderItemsList.innerHTML = items.map(i =>
        `<div class="order-item"><span>${i.productName} x${i.quantity}</span><span>₱${i.subtotal.toFixed(2)}</span></div>`
    ).join('');

    document.getElementById('modalSubtotal').textContent = `₱${subtotal.toFixed(2)}`;
    
    // Add discount row to modal
    const discountRow = document.querySelector('.order-totals .discount-row');
    if (!discountRow) {
        const orderTotals = document.querySelector('.order-totals');
        const subtotalRow = orderTotals.querySelector('.total-row:first-child');
        const discountHtml = `
            <div class="total-row discount-row">
                <span>Discount (${currentDiscountPercentage}%):</span>
                <span>-₱${discountAmount.toFixed(2)}</span>
            </div>
        `;
        subtotalRow.insertAdjacentHTML('afterend', discountHtml);
    } else {
        discountRow.innerHTML = `<span>Discount (${currentDiscountPercentage}%):</span><span>-₱${discountAmount.toFixed(2)}</span>`;
    }
    
    document.getElementById('modalTotal').textContent = `₱${total.toFixed(2)}`;
    document.getElementById('selectedPaymentMethod').textContent = selectedPaymentMethod;

    const cashSection = document.getElementById('cashInputSection');
    const digitalSection = document.getElementById('digitalPaymentSection');
    const minimumAmountWarning = document.getElementById('minimumAmountWarning');

    if (selectedPaymentMethod === 'Cash') {
        cashSection.style.display = 'block';
        digitalSection.style.display = 'none';
        document.getElementById('customerCash').value = '';
        document.getElementById('changeDisplay').style.display = 'none';
        document.getElementById('customerCash').oninput = () => calculateChange(total);
    } else {
        cashSection.style.display = 'none';
        digitalSection.style.display = 'block';

    }
}

function calculateChange(total) {
    const subtotal = parseFloat(document.getElementById('modalSubtotal').textContent.replace('₱', ''));
    const discountAmount = subtotal * (currentDiscountPercentage / 100);
    const discountedTotal = Math.max(0, subtotal - discountAmount);

    const cash = parseFloat(document.getElementById('customerCash').value) || 0;
    const change = cash - discountedTotal;
    const changeDisplay = document.getElementById('changeDisplay');
    const changeAmount = document.getElementById('changeAmount');

    if (cash > 0) {
        changeDisplay.style.display = 'block';
        if (change < 0) {
            changeDisplay.style.background = '#f8d7da';
            changeDisplay.style.color = '#721c24';
            changeAmount.textContent = `₱${Math.abs(change).toFixed(2)} (Insufficient)`;
        } else {
            changeDisplay.style.background = '#d4edda';
            changeDisplay.style.color = '#155724';
            changeAmount.textContent = `₱${change.toFixed(2)}`;
        }
    } else {
        changeDisplay.style.display = 'none';
    }
}

// ------------------------- Confirm & Process Order -------------------------
async function confirmOrder() {
    const total = parseFloat(document.getElementById('modalTotal').textContent.replace('₱', ''));

    if (selectedPaymentMethod === 'Cash') {
        await processCashTransaction(total);
    } else if (selectedPaymentMethod === 'GCash') {
        await processGCashTransaction(total);
    }
}

async function processCashTransaction(total) {
    const cash = parseFloat(document.getElementById('customerCash').value) || 0;
    if (cash < total) {
        showToast('Insufficient cash received. Please enter correct amount.', 'error');
        return;
    }
    await finalizeTransaction();
}

async function processGCashTransaction(total) {
    const referenceNumber = document.getElementById('referenceNumber').value;
    
    if (!referenceNumber || referenceNumber.trim() === '') {
        showToast('Please enter the GCash Reference Number', 'error');
        document.getElementById('referenceNumber').focus();
        return;
    }

    await finalizeTransaction();
}

// ------------------------- Finalize Transaction -------------------------
let isProcessingTransaction = false;
async function finalizeTransaction() {
    if (isProcessingTransaction) {
        console.log('Transaction already being processed, skipping duplicate call');
        return;
    }

    isProcessingTransaction = true;

    try {
        let cartData;
        let discountPercentage = currentDiscountPercentage;

        if (selectedPaymentMethod === 'GCash') {
             // For GCash, we get the current cart directly just like Cash
            try {
                const res = await fetch('/POS/GetCartJson');
                const result = await res.json();
                if (!result.success) throw new Error('Failed to load cart');
                cartData = result.cart;
            } catch {
                showToast('Error loading cart data', 'error');
                isProcessingTransaction = false;
                return;
            }
        } else {
            try {
                const res = await fetch('/POS/GetCartJson');
                const result = await res.json();
                if (!result.success) {
                    showToast('Error loading cart data', 'error');
                    isProcessingTransaction = false;
                    return;
                }
                cartData = result.cart;
            } catch {
                showToast('Error loading cart data', 'error');
                isProcessingTransaction = false;
                return;
            }
        }

        const subtotal = cartData.subtotal || 0;
        const discountAmount = subtotal * (discountPercentage / 100); // ✅ Use the correct discount percentage
        const total = Math.max(0, subtotal - discountAmount);

        const transactionData = {
            PaymentMethod: selectedPaymentMethod,
            ReferenceNumber: selectedPaymentMethod === 'GCash' ? document.getElementById('referenceNumber').value : '', // Add Ref #
            CustomerName: document.getElementById('customerName')?.value || '',
            CustomerPhone: document.getElementById('customerPhone')?.value || '',
            CustomerType: document.querySelector('input[name="customerType"]:checked')?.value || 'Regular', // Capture Customer Type
            Notes: '',
            DiscountPercentage: discountPercentage, // ✅ Use the correct discount percentage
            DiscountAmount: discountAmount,
            CashReceived: selectedPaymentMethod === 'Cash'
                ? parseFloat(document.getElementById('customerCash').value) || 0
                : 0,
            Change: selectedPaymentMethod === 'Cash'
                ? Math.max(0, (parseFloat(document.getElementById('customerCash').value) || 0) - total)
                : 0
        };

        const confirmBtn = document.getElementById('confirmBtn');
        if (confirmBtn) {
            confirmBtn.disabled = true;
            confirmBtn.innerHTML = '<i class="fas fa-spinner fa-spin"></i> Processing...';
        }

        const response = await fetch('/POS/ProcessTransaction', {
            method: 'POST',
            headers: {
                'Content-Type': 'application/json',
                'RequestVerificationToken': document.querySelector('input[name="__RequestVerificationToken"]').value
            },
            body: JSON.stringify(transactionData)
        });

        const data = await response.json();

        if (data.success) {
            showToast(`Transaction completed! Receipt: ${data.transactionNumber}`, 'success');

            const transactionRecord = {
                ...cartData,
                transactionNumber: data.transactionNumber,
                paymentMethod: selectedPaymentMethod,
                cashierName: data.cashierName,
                discountPercentage: discountPercentage, // ✅ Use the correct discount percentage
                discount: discountAmount,
                subtotal: subtotal,
                total: total,
                cashReceived: selectedPaymentMethod === 'Cash'
                    ? parseFloat(document.getElementById('customerCash').value) || 0
                    : 0,
                change: selectedPaymentMethod === 'Cash'
                    ? Math.max(0, (parseFloat(document.getElementById('customerCash').value) || 0) - total)
                    : 0,
                referenceNumber: selectedPaymentMethod === 'GCash' ? document.getElementById('referenceNumber').value : '', // Add Ref #
                transactionDate: new Date().toISOString()
            };

            saveTransactionToHistory(transactionRecord);
            window.lastTransaction = transactionRecord;

            // ✅ Clean up all pending data
            sessionStorage.removeItem('pendingPayment');
            sessionStorage.removeItem('pendingCartData');
            sessionStorage.removeItem('pendingDiscount');

            // ✅ CLEAR CUSTOMER INFORMATION AND DISCOUNT
            clearCustomerInfoAndDiscount();

            // ✅ Reset Payment Method and Reference Number
            selectPaymentMethod('Cash');
            const refInput = document.getElementById('referenceNumber');
            if (refInput) refInput.value = '';

            const orderModalEl = document.getElementById('orderConfirmationModal');
            const modal = bootstrap.Modal.getInstance(orderModalEl);
            
            if (modal) {
                // Wait for the modal to be fully hidden before trying to show the receipt logic
                // This prevents backdrop/focus issues ("frozen screen")
                const hiddenHandler = function() {
                    orderModalEl.removeEventListener('hidden.bs.modal', hiddenHandler);
                    showReceiptModal();
                };
                orderModalEl.addEventListener('hidden.bs.modal', hiddenHandler);
                modal.hide();
            } else {
                // Fallback
                showReceiptModal();
            }

            setTimeout(() => {
                fetchPost('/POS/ClearCart', {}).then(() => updateCartDisplay());
            }, 1000);

        } else {
            showToast(data.message || 'Transaction failed', 'error');
        }
    } catch (error) {
        showToast('Error processing transaction: ' + error.message, 'error');
    } finally {
        isProcessingTransaction = false;
        const confirmBtn = document.getElementById('confirmBtn');
        if (confirmBtn) {
            confirmBtn.disabled = false;
            confirmBtn.innerHTML = '<i class="fas fa-check"></i> Confirm Order';
        }
    }
}

function clearCustomerInfoAndDiscount() {
    // Clear input fields
    document.getElementById('customerName').value = '';
    document.getElementById('customerPhone').value = '';
    
    // Reset radio button to Regular
    const regularRadio = document.getElementById('typeRegular');
    if (regularRadio) regularRadio.checked = true;

    document.getElementById('discountPercentage').value = '';

    // Clear session data
    fetchPost('/POS/ClearCustomerInfo', {})
        .then(() => {
            console.log('Customer info cleared from session');
        })
        .catch(err => {
            console.error('Error clearing customer info:', err);
        });

    // Reset discount
    currentDiscountPercentage = 0;

    // Update cart display
    updateCartDisplayWithDiscount();
}


// ------------------------- Receipt Functions -------------------------
function showReceiptModal() {
    if (!window.lastTransaction) {
        showToast('No transaction data available for printing', 'error');
        return;
    }
    const transaction = window.lastTransaction;
    const receiptContent = generateReceiptHTML(transaction);
    const receiptElement = document.getElementById('receiptContent');
    if (receiptElement) receiptElement.innerHTML = receiptContent;
    
    // safe way to get modal
    const modalEl = document.getElementById('receiptModal');
    const modal = bootstrap.Modal.getOrCreateInstance(modalEl);
    modal.show();

    // Clear customer info when receipt modal is closed
    // Ensure we don't add duplicate listeners
    modalEl.removeEventListener('hidden.bs.modal', handleReceiptHidden);
    modalEl.addEventListener('hidden.bs.modal', handleReceiptHidden);
}

function handleReceiptHidden() {
     clearCustomerInfoAndDiscount();
}

function printReceipt() {
    if (!window.lastTransaction) {
        showToast('No transaction data available for printing', 'error');
        return;
    }

    // Remove existing frame if any to ensure fresh state
    const existingFrame = document.getElementById('printFrame');
    if (existingFrame) {
        document.body.removeChild(existingFrame);
    }

    // Create new iframe
    const printFrame = document.createElement('iframe');
    printFrame.id = 'printFrame';
    // Hide it off-screen (display:none can block printing in some browsers)
    printFrame.style.position = 'fixed';
    printFrame.style.left = '-10000px';
    printFrame.style.top = '0px';
    printFrame.style.width = '0px';
    printFrame.style.height = '0px';
    printFrame.style.border = 'none';
    document.body.appendChild(printFrame);

    const transaction = window.lastTransaction;
    const doc = printFrame.contentWindow.document;
    
    doc.open();
    doc.write(`
        <!DOCTYPE html>
        <html>
            <head>
                <title>Receipt - ${transaction.transactionNumber}</title>
                <link rel="stylesheet" href="/css/pos.css?v=${new Date().getTime()}" type="text/css" />
                <style>
                    /* Inline fallback to match pos.css print styles */
                    @media print {
                        @page { size: auto; margin: 0mm; }
                        body { margin: 0; padding: 0; }
                        .receipt-container { 
                            width: 72mm !important; 
                            max-width: none !important; 
                            margin: 0 auto !important; /* Center horizontally */
                            padding: 10px !important; 
                            border: 1px solid #ccc !important; 
                            border-radius: 12px !important;
                            box-shadow: none !important;
                        }
                    }
                </style>
            </head>
            <body>
                ${generateReceiptHTML(transaction)}
            </body>
        </html>
    `);
    doc.close();

    // specific listener for loading
    printFrame.onload = function() {
        // Slight delay to ensure CSS is applied
        setTimeout(() => {
            try {
                printFrame.contentWindow.focus(); // Required for some browsers
                printFrame.contentWindow.print();
            } catch (e) {
                console.error('Printing failed', e);
                showToast('Printing failed: ' + e.message, 'error');
            }
        }, 500);
    };
    
    // Fallback for onload if it doesn't fire (e.g. cached sometimes)
    // but doc.close() triggers load usually. 
}

function generateReceiptHTML(transaction) {
    const transactionDate = new Date(transaction.transactionDate);
    const date = transactionDate.toLocaleDateString('en-PH', { year: 'numeric', month: '2-digit', day: '2-digit' });
    const time = transactionDate.toLocaleTimeString('en-PH', { hour: '2-digit', minute: '2-digit' });

    let itemsHTML = transaction.items.map(item => `
        <div class="receipt-item">
            <span>${item.productName} x${item.quantity}</span>
            <span>₱${item.subtotal.toFixed(2)}</span>
        </div>
    `).join('');

    let discountHTML = '';
    if (transaction.discount && transaction.discount > 0) {
        discountHTML = `
            <div class="receipt-total-row discount-row">
                <span>Discount (${transaction.discountPercentage || 0}%):</span>
                <span>-₱${transaction.discount.toFixed(2)}</span>
            </div>
        `;
    }

    let paymentInfo = '';
    if (transaction.paymentMethod === 'Cash') {
        paymentInfo = `
            <div class="receipt-total-row">
                <span>Cash Received:</span>
                <span>₱${transaction.cashReceived.toFixed(2)}</span>
            </div>
            <div class="receipt-total-row">
                <span>Change:</span>
                <span>₱${transaction.change.toFixed(2)}</span>
            </div>
        `;
    }

    return `
        <div class="receipt-container">
            <div class="receipt-header">
                <div class="receipt-logo">
                    <div class="logo-icon">🛒</div>
                </div>
                <h2 class="receipt-title">RECEIPT</h2>
            </div>

            <div class="receipt-divider"></div>

            <div class="receipt-info">
                <div class="receipt-info-row">
                    <span>Date:</span>
                    <span>${date}</span>
                </div>
                <div class="receipt-info-row">
                    <span>Time:</span>
                    <span>${time}</span>
                </div>
                <div class="receipt-info-row">
                    <span>Receipt #:</span>
                    <span>${transaction.transactionNumber}</span>
                </div>
                ${transaction.customerName ? `
                    <div class="receipt-info-row">
                        <span>Customer:</span>
                        <span>${transaction.customerName}</span>
                    </div>` : ''}
                <div class="receipt-info-row">
                    <span>Cashier:</span>
                    <span>${transaction.cashierName}</span>
                </div>
            </div>

            <div class="receipt-divider"></div>

            <div class="receipt-items">
                ${itemsHTML}
            </div>

            <div class="receipt-divider"></div>

            <div class="receipt-totals">
                <div class="receipt-total-row">
                    <span>Subtotal:</span>
                    <span>₱${transaction.subtotal.toFixed(2)}</span>
                </div>
                ${discountHTML}
                ${paymentInfo}
                <div class="receipt-total-row final">
                    <span>Total:</span>
                    <span>₱${transaction.total.toFixed(2)}</span>
                </div>
            </div>

            <div class="receipt-divider"></div>

            <div class="receipt-footer">
                <p class="thank-you">Thank you for your business!</p>
                <p class="payment-method">Payment: ${transaction.paymentMethod}</p>
                ${transaction.referenceNumber ? `<p class="payment-method">Ref #: ${transaction.referenceNumber}</p>` : ''}
                <p class="company-name">MK.Pharmacy Point of Sale</p>
                <div class="receipt-divider"></div>
                <p muted class="return-policy company-name" style="font-size: 10px; text-align: center; font-weight: bold; margin-top: 10px;">
                    Please note that all sales are final. We encourage you to review your order details before checkout, as we are unable to process returns or refunds once a transaction has been completed.
                </p>
            </div>
        </div>
    `;
}


// ------------------------- Discount Functions -------------------------
let currentDiscountPercentage = 0;
let isApplyingDiscount = false; // Flag to prevent duplicate calls

function applyDiscount() {
    if (isApplyingDiscount) return; // Prevent multiple simultaneous calls
    isApplyingDiscount = true;

    const discountInput = document.getElementById('discountPercentage');
    const discount = parseFloat(discountInput.value) || 0;

    if (discount < 0 || discount > 100) {
        showToast('Please enter a valid discount percentage between 0 and 100', 'error');
        isApplyingDiscount = false;
        return;
    }

    currentDiscountPercentage = discount;
    updateCartDisplayWithDiscount();
    saveDiscount();

    // Only show toast if discount is > 0
    if (discount > 0) {
        showToast(`Discount of ${discount}% applied`, 'success');
    } else {
        showToast('Discount cleared', 'info');
    }

    setTimeout(() => {
        isApplyingDiscount = false;
    }, 1000);
}

function applyDiscountFromInput() {
    // Only apply if user manually changes the input (not from code)
    const discountInput = document.getElementById('discountPercentage');
    const discount = parseFloat(discountInput.value) || 0;

    if (discount < 0 || discount > 100) {
        showToast('Please enter a valid discount percentage between 0 and 100', 'error');
        discountInput.value = currentDiscountPercentage; // Reset to previous value
        return;
    }

    // If value didn't change, don't do anything
    if (discount === currentDiscountPercentage) {
        return;
    }

    currentDiscountPercentage = discount;
    updateCartDisplayWithDiscount();

    // Save to server but don't show toast here - let the updateCartDisplayWithDiscount handle it
    fetchPost('/POS/SaveDiscount', {
        DiscountPercentage: currentDiscountPercentage
    });
}

function clearDiscount() {
    currentDiscountPercentage = 0;
    document.getElementById('discountPercentage').value = '';

    // Update cart display first
    updateCartDisplayWithDiscount();

    // Save to server
    fetchPost('/POS/SaveDiscount', {
        DiscountPercentage: 0
    });

    // Only show one toast
    showToast('Discount cleared', 'info');
}

function updateCartDisplayWithDiscount() {
    fetch('/POS/GetCartJson')
        .then(res => res.json())
        .then(data => {
            if (data.success) {
                updateCartItems(data.cart.items || []);
                updateCartSummaryWithDiscount(data.cart.subtotal || 0, data.cart.total || 0);
            } else {
                showToast('Error loading cart data', 'error');
            }
        });
}

function updateCartSummaryWithDiscount(subtotal, total) {
    // Calculate discount amount
    const discountAmount = subtotal * (currentDiscountPercentage / 100);
    const finalTotal = Math.max(0, subtotal - discountAmount);

    document.getElementById('subtotal').textContent = `₱${subtotal.toFixed(2)}`;
    document.getElementById('discountAmount').textContent = `-₱${discountAmount.toFixed(2)}`;
    document.getElementById('total').textContent = `₱${finalTotal.toFixed(2)}`;

    // Show discount percentage
    const discountPercentageText = document.getElementById('discountPercentageText');
    if (currentDiscountPercentage > 0) {
        discountPercentageText.textContent = `(${currentDiscountPercentage}%)`;
        discountPercentageText.style.display = 'inline';
    } else {
        discountPercentageText.style.display = 'none';
    }
}


// ------------------------- Transaction History Functions -------------------------
function saveTransactionToHistory(transaction) {
    transactionHistory.unshift(transaction);
}

function showTransactionHistory() {
    const modal = bootstrap.Modal.getOrCreateInstance(document.getElementById('transactionHistoryModal'));
    modal.show();
    fetchTransactionHistory();
}

async function fetchTransactionHistory(search = "", dateFrom = "", dateTo = "") {
    const params = new URLSearchParams({ search, dateFrom, dateTo });
    const response = await fetch(`/POS/GetTransactionHistory?${params}`);
    const data = await response.json();

    transactionHistory = (Array.isArray(data) ? data : (data.transactions || [])).map(t => {
        return {
            transactionNumber: t.transactionNumber,
            transactionDate: t.transactionDate,
            customerName: t.customerName || 'Walk-in',
            customerType: t.customerType || 'Regular',
            paymentMethod: t.paymentMethod || 'Cash',
            total: t.total || 0,
            subtotal: t.subtotal || t.total || 0,
            discount: t.discount || 0,
            discountPercentage: t.discountPercentage || 0, // Add this line
            referenceNumber: t.referenceNumber || '', // ✅ Map reference number
            cashReceived: t.cashReceived || 0,
            change: t.change || 0,
            items: (t.items || []).map(item => ({
                productId: item.productId,
                productName: item.productName || `Product #${item.productId}`,
                quantity: item.quantity,
                price: item.unitPrice,
                subtotal: item.quantity * item.unitPrice
            })),
            cashierName: t.cashierName || 'Staff'
        };
    });

    renderTransactionHistory(transactionHistory);
}



function filterTransactions() {
    const search = document.getElementById('searchTransaction').value.trim();
    const dateFrom = document.getElementById('dateFrom').value;
    const dateTo = document.getElementById('dateTo').value;

    fetchTransactionHistory(search, dateFrom, dateTo);
}

function clearFilters() {
    document.getElementById('searchTransaction').value = '';
    document.getElementById('dateFrom').value = '';
    document.getElementById('dateTo').value = '';
    fetchTransactionHistory();
}

function viewTransactionDetails(transactionNumber) {
    const transaction = transactionHistory.find(t => t.transactionNumber === transactionNumber);
    if (!transaction) {
        showToast('Transaction not found', 'error');
        return;
    }

    window.lastTransaction = {
        transactionNumber: transaction.transactionNumber,
        transactionDate: transaction.transactionDate,
        customerName: transaction.customerName || 'Walk-in',
        paymentMethod: transaction.paymentMethod || 'Cash',
        items: transaction.items || [],
        subtotal: transaction.subtotal || transaction.total || 0,
        discount: transaction.discount || 0,
        discountPercentage: transaction.discountPercentage || 0,
        referenceNumber: transaction.referenceNumber || '', // ✅ Map reference number
        total: transaction.total || 0,
        cashReceived: transaction.cashReceived || 0,
        change: transaction.change || 0,
        cashierName: transaction.cashierName || 'Staff'
    };

    // Get the transaction history modal instance
    const transactionModal = bootstrap.Modal.getInstance(document.getElementById('transactionHistoryModal'));

    // Hide transaction history modal
    if (transactionModal) {
        transactionModal.hide();
    }

    // Show receipt modal after a short delay
    setTimeout(() => {
        showReceiptModal();

        // When receipt modal is closed, show transaction history modal again
        const receiptModal = document.getElementById('receiptModal');
        receiptModal.addEventListener('hidden.bs.modal', function () {
            // Show transaction history modal again
            if (transactionModal) {
                setTimeout(() => {
                    transactionModal.show();
                }, 300);
            }
        }, { once: true }); // Use once to prevent multiple listeners
    }, 300);
}
function reprintTransaction(transactionNumber) {
    const transaction = transactionHistory.find(t => t.transactionNumber === transactionNumber);
    if (!transaction) {
        showToast('Transaction not found', 'error');
        return;
    }

    window.lastTransaction = {
        transactionNumber: transaction.transactionNumber,
        transactionDate: transaction.transactionDate,
        customerName: transaction.customerName || 'Walk-in',
        paymentMethod: transaction.paymentMethod || 'Cash',
        items: transaction.items || [],
        subtotal: transaction.subtotal || transaction.total || 0,
        discount: transaction.discount || 0,
        discountPercentage: transaction.discountPercentage || 0,
        referenceNumber: transaction.referenceNumber || '', // ✅ Map reference number
        total: transaction.total || 0,
        cashReceived: transaction.cashReceived || 0,
        change: transaction.change || 0,
        cashierName: transaction.cashierName || 'Staff'
    };

    printReceipt();
}

let currentTransactionPage = 1;
const transactionsPerPage = 10;
let allTransactions = [];

function renderTransactionHistory(transactions) {
    allTransactions = transactions;
    renderTransactionPage(currentTransactionPage);
}

function renderTransactionPage(page) {
    currentTransactionPage = page;
    const start = (page - 1) * transactionsPerPage;
    const end = start + transactionsPerPage;
    const pageTransactions = allTransactions.slice(start, end);

    const tableBody = document.getElementById("transactionHistoryTable");
    tableBody.innerHTML = "";

    pageTransactions.forEach(t => {
        const itemCount = t.items ? t.items.length : 0;
        const itemText = itemCount === 1 ? '1 item' : `${itemCount} items`;

        let badgeClass = 'badge-regular';
        const cType = t.customerType || 'Regular';
        if (cType === 'Senior') badgeClass = 'badge-senior';
        else if (cType === 'PWD') badgeClass = 'badge-pwd';

        tableBody.innerHTML += `
            <tr>
                <td><strong>${t.transactionNumber}</strong></td>
                <td>${new Date(t.transactionDate).toLocaleString()}</td>
                <td>${t.customerName}</td>
                <td><span class="badge ${badgeClass}">${cType}</span></td>
                <td>${itemText}</td>
                <td><strong>₱${(t.total || 0).toFixed(2)}</strong></td>
                <td><span class="badge bg-${t.paymentMethod === 'Cash' ? 'cash' : 'primary'}">${t.paymentMethod}</span></td>
                <td>
                    <button class="btn btn-sm btn-outline-primary" onclick="viewTransactionDetails('${t.transactionNumber}')">
                        <i class="fas fa-eye"></i>
                    </button>
                    <button class="btn btn-sm btn-outline-success" onclick="reprintTransaction('${t.transactionNumber}')">
                        <i class="fas fa-print primary-color"></i>
                    </button>
                </td>
            </tr>
        `;
    });

    renderTransactionPagination();
}

function renderTransactionPagination() {
    const totalPages = Math.ceil(allTransactions.length / transactionsPerPage);
    const pagination = document.getElementById("transactionPagination");
    const pageInfo = document.getElementById("transactionPageInfo");

    pagination.innerHTML = "";

    for (let i = 1; i <= totalPages; i++) {
        pagination.innerHTML += `
            <li class="page-item ${i === currentTransactionPage ? 'active' : ''}">
                <button class="page-link" onclick="renderTransactionPage(${i})">${i}</button>
            </li>
        `;
    }

    if (pageInfo) {
        const start = (currentTransactionPage - 1) * transactionsPerPage + 1;
        const end = Math.min(currentTransactionPage * transactionsPerPage, allTransactions.length);
        pageInfo.textContent = `Showing ${start}-${end} of ${allTransactions.length} transactions`;
    }
}

// ------------------------- Pending Payment Check -------------------------
async function checkPendingPayment() {
    const pendingPaymentStr = sessionStorage.getItem('pendingPayment');
    if (!pendingPaymentStr) return;

    try {
        const pendingPayment = JSON.parse(pendingPaymentStr);

        if (sessionStorage.getItem('paymentProcessed_' + pendingPayment.checkoutSessionId)) {
            sessionStorage.removeItem('pendingPayment');
            sessionStorage.removeItem('pendingCartData');
            sessionStorage.removeItem('pendingDiscount'); // ✅ Clean up discount
            return;
        }

        const paymentTime = new Date(pendingPayment.timestamp);
        const now = new Date();
        const hoursDiff = (now - paymentTime) / (1000 * 60 * 60);

        if (hoursDiff > 1) {
            sessionStorage.removeItem('pendingPayment');
            sessionStorage.removeItem('pendingCartData');
            sessionStorage.removeItem('pendingDiscount'); // ✅ Clean up discount
            showToast('Pending payment session expired', 'info');
            return;
        }

        if (isProcessingTransaction) {
            console.log('Already processing transaction, skipping duplicate');
            return;
        }

        try {
            const verificationResponse = await fetchPost('/POS/VerifyPayMongoPayment', {
                checkoutSessionId: pendingPayment.checkoutSessionId
            });

            if (verificationResponse.success && verificationResponse.paymentStatus === 'paid') {
                sessionStorage.setItem('paymentProcessed_' + pendingPayment.checkoutSessionId, 'true');

                if (pendingPayment.customerName) {
                    const nameInput = document.getElementById('customerName');
                    if (nameInput) nameInput.value = pendingPayment.customerName;
                }
                if (pendingPayment.customerPhone) {
                    const phoneInput = document.getElementById('customerPhone');
                    if (phoneInput) phoneInput.value = pendingPayment.customerPhone;
                }

                // ✅ Restore discount information
                const pendingDiscount = sessionStorage.getItem('pendingDiscount');
                if (pendingDiscount) {
                    const discountInfo = JSON.parse(pendingDiscount);
                    currentDiscountPercentage = discountInfo.percentage;
                    // Update UI to show the discount is applied
                    document.getElementById('discountPercentage').value = currentDiscountPercentage;
                    updateCartDisplayWithDiscount();
                }

                selectedPaymentMethod = 'Digital';
                await finalizeTransaction();
            } else {
                throw new Error('Payment not verified');
            }
        } catch (error) {
            console.warn('Server verification failed, using fallback check');

            sessionStorage.setItem('paymentProcessed_' + pendingPayment.checkoutSessionId, 'true');

            if (pendingPayment.customerName) {
                const nameInput = document.getElementById('customerName');
                if (nameInput) nameInput.value = pendingPayment.customerName;
            }
            if (pendingPayment.customerPhone) {
                const phoneInput = document.getElementById('customerPhone');
                if (phoneInput) phoneInput.value = pendingPayment.customerPhone;
            }

            // ✅ Restore discount information in fallback too
            const pendingDiscount = sessionStorage.getItem('pendingDiscount');
            if (pendingDiscount) {
                const discountInfo = JSON.parse(pendingDiscount);
                currentDiscountPercentage = discountInfo.percentage;
                // Update UI to show the discount is applied
                document.getElementById('discountPercentage').value = currentDiscountPercentage;
                updateCartDisplayWithDiscount();
            }

            selectedPaymentMethod = 'Digital';
            await finalizeTransaction();
        }

    } catch (error) {
        console.error('Error processing pending payment:', error);
        sessionStorage.removeItem('pendingPayment');
        sessionStorage.removeItem('pendingCartData');
        sessionStorage.removeItem('pendingDiscount'); // ✅ Clean up discount
        showToast('Error processing payment return', 'error');
    }
}

// ------------------------- Notification System -------------------------
let lastToastMessage = '';
let lastToastTime = 0;

function showToast(message, type = 'success') {
    const now = Date.now();
    const timeSinceLastToast = now - lastToastTime;

    // Prevent duplicate toasts within 1 second
    if (message === lastToastMessage && timeSinceLastToast < 1000) {
        console.log('Duplicate toast prevented:', message);
        return;
    }

    lastToastMessage = message;
    lastToastTime = now;

    console.log(`Toast triggered: ${message}, Type: ${type}`);

    let container = document.getElementById('toastContainer');
    if (!container) {
        container = document.createElement('div');
        container.id = 'toastContainer';
        container.style.cssText = `
            position: fixed;
            top: 20px;
            right: 20px;
            z-index: 9999;
            max-width: 350px;
            pointer-events: none;
        `;
        document.body.appendChild(container);
    }

    // Remove any existing toasts of the same type/message
    const existingToasts = container.querySelectorAll('.alert');
    existingToasts.forEach(toast => {
        if (toast.textContent.includes(message)) {
            toast.remove();
        }
    });

    const alertType = type === 'error' ? 'danger' : type;
    const toast = document.createElement('div');
    toast.className = `alert alert-${alertType} alert-dismissible fade show`;
    toast.style.cssText = `
        margin-bottom: 10px;
        box-shadow: 0 4px 12px rgba(0,0,0,0.15);
        border-radius: 8px;
        animation: slideInRight 0.3s ease-out;
        pointer-events: all;
    `;

    if (!document.getElementById('toastAnimations')) {
        const style = document.createElement('style');
        style.id = 'toastAnimations';
        style.textContent = `
            @keyframes slideInRight {
                from {
                    transform: translateX(100%);
                    opacity: 0;
                }
                to {
                    transform: translateX(0);
                    opacity: 1;
                }
            }
            @keyframes slideOutRight {
                from {
                    transform: translateX(0);
                    opacity: 1;
                }
                to {
                    transform: translateX(100%);
                    opacity: 0;
                }
            }
        `;
        document.head.appendChild(style);
    }
    const icons = {
        success: '<i class="fa-solid fa-circle-check text-success"></i>',
        error: '<i class="fa-solid fa-circle-xmark text-danger"></i>',
        warning: '<i class="fa-solid fa-triangle-exclamation text-warning"></i>',
        info: '<i class="fa-solid fa-circle-info text-info"></i>'
    };

    toast.innerHTML = `
        <div style="display: flex; align-items: center; gap: 10px;">
            <span style="font-size: 16px;">${icons[type] || '💬'}</span>
            <span style="flex: 1;">${message}</span>
            <button type="button" class="btn-close" onclick="this.closest('.alert').remove()"></button>
        </div>
    `;

    container.appendChild(toast);

    setTimeout(() => {
        if (toast.parentElement) {
            toast.style.animation = 'slideOutRight 0.3s ease-out forwards';
            setTimeout(() => {
                if (toast.parentElement) {
                    toast.remove();
                }
            }, 300);
        }
    }, type === 'error' ? 5000 : 3000);
}

// ------------------------- Helpers -------------------------
function animateButton(button, text) {
    const original = button.innerHTML;
    button.style.background = 'linear-gradient(135deg, #27ae60, #2ecc71)';
    button.innerHTML = `<i class="fas fa-check"></i> ${text}`;
    button.disabled = true;
    setTimeout(() => {
        button.style.background = '';
        button.innerHTML = original;
        button.disabled = false;
    }, 1500);
}

function fetchPost(url, data) {
    return fetch(url, {
        method: 'POST',
        headers: {
            'Content-Type': 'application/json',
            'RequestVerificationToken': document.querySelector('input[name="__RequestVerificationToken"]').value
        },
        body: JSON.stringify(data)
    }).then(res => res.json()).catch(err => {
        throw err;
    });
}

// ------------------------- Product Filtering -------------------------
function setupEventListeners() {
    const searchInput = document.getElementById('productSearch');

    // Add input event listener WITHOUT debouncing
    if (searchInput) {
        searchInput.addEventListener('input', (e) => {
            const searchTerm = e.target.value.trim().toLowerCase();
            applyFilters();
        });
    }

    document.getElementById('categoryFilter')?.addEventListener('change', applyFilters);
    document.getElementById('brandFilter')?.addEventListener('change', applyFilters);
    document.getElementById('classificationFilter')?.addEventListener('change', applyFilters);
    document.getElementById('categoryFilter')?.addEventListener('change', applyFilters);
    document.getElementById('brandFilter')?.addEventListener('change', applyFilters);
    document.querySelectorAll('.payment-btn').forEach(btn => btn.addEventListener('click', () => selectPaymentMethod(btn.getAttribute('data-payment'))));
    
    // Save customer info automatically and apply discounts when radio buttons change
    document.querySelectorAll('input[name="customerType"]').forEach(radio => {
        radio.addEventListener('change', (e) => {
            saveCustomerInfo();

            const type = e.target.value;
            const discountInput = document.getElementById('discountPercentage');
            
            if (type === 'PWD' || type === 'Senior') {
                if (discountInput) discountInput.value = 20;
                currentDiscountPercentage = 20;
                updateCartDisplayWithDiscount(); // Updates UI and Totals
                saveDiscount(); // Persist to Session
                showToast(`20% Discount applied for ${type}`, 'success');
            } else {
                if (discountInput) discountInput.value = 0;
                currentDiscountPercentage = 0;
                updateCartDisplayWithDiscount();
                saveDiscount();
                // Optional: showToast('Discount removed', 'info');
            }
        });
    });

    // ✅ Instant Search for Transaction History with Debounce
    const transactionSearchInput = document.getElementById('searchTransaction');
    if (transactionSearchInput) {
        let debounceTimer;
        transactionSearchInput.addEventListener('input', (e) => {
            clearTimeout(debounceTimer);
            debounceTimer = setTimeout(() => {
                filterTransactions();
            }, 300); // 300ms delay to prevent excessive API calls
        });
    }
}

function applyFilters() {
    const searchInput = document.getElementById('productSearch');
    const searchTerm = searchInput ? searchInput.value : '';
    const categoryFilter = document.getElementById('categoryFilter')?.value || '';
    const brandFilter = document.getElementById('brandFilter')?.value || '';
    const classificationFilter = document.getElementById('classificationFilter')?.value || '';

    // Normalize the search term before passing it
    const normalizedSearchTerm = searchTerm.trim().toLowerCase();

    // Remove any loading indicator
    if (searchInput) {
        searchInput.classList.remove('searching');
    }

    // Direct filter without delay
    filterProducts(normalizedSearchTerm, categoryFilter, brandFilter, classificationFilter);
}

let currentPage = 1;
const productsPerPage = 9;
let filteredProducts = [];

function paginateProducts() {
    const productsGrid = document.getElementById('productsGrid');
    const allProducts = Array.from(document.querySelectorAll('.product-card'));
    const products = filteredProducts.length ? filteredProducts : allProducts;
    const totalPages = Math.ceil(products.length / productsPerPage);

    // If no products after filtering, show message
    if (products.length === 0) {
        const existingMessage = productsGrid.querySelector('.no-products-message');
        if (!existingMessage) {
            showNoProductsMessage(productsGrid);
        }
        renderPaginationButtons(0); // Hide pagination
        return;
    }

    // Remove any existing "no products" message
    const existingMessage = productsGrid.querySelector('.no-products-message');
    if (existingMessage) {
        existingMessage.remove();
    }

    // Hide all products first
    allProducts.forEach(p => p.style.display = 'none');

    // Show products for current page
    const start = (currentPage - 1) * productsPerPage;
    const end = start + productsPerPage;
    products.slice(start, end).forEach(p => p.style.display = 'block');

    renderPaginationButtons(totalPages);
}

function renderPaginationButtons(totalPages) {
    const container = document.getElementById('productsPagination');
    container.innerHTML = '';

    if (totalPages <= 1) return;

    // Previous button
    if (currentPage > 1) {
        const prevBtn = document.createElement('button');
        prevBtn.innerHTML = '<i class="fas fa-chevron-left"></i>';
        prevBtn.className = 'btn btn-sm btn-outline-primary mx-1';
        prevBtn.onclick = () => {
            currentPage--;
            paginateProducts();
        };
        container.appendChild(prevBtn);
    }

    // Page number buttons
    for (let i = 1; i <= totalPages; i++) {
        const btn = document.createElement('button');
        btn.textContent = i;
        btn.className = `btn btn-sm mx-1 ${i === currentPage ? 'btn-primary' : 'btn-outline-primary'}`;
        btn.onclick = () => {
            currentPage = i;
            paginateProducts();
        };
        container.appendChild(btn);
    }

    // Next button
    if (currentPage < totalPages) {
        const nextBtn = document.createElement('button');
        nextBtn.innerHTML = '<i class="fas fa-chevron-right"></i>';
        nextBtn.className = 'btn btn-sm btn-outline-primary mx-1';
        nextBtn.onclick = () => {
            currentPage++;
            paginateProducts();
        };
        container.appendChild(nextBtn);
    }
}

function filterProducts(searchTerm = '', categoryFilter = '', brandFilter = '', classificationFilter = '') {
    const productsGrid = document.getElementById('productsGrid');
    const allProducts = Array.from(document.querySelectorAll('.product-card'));

    // Normalize search term
    const normalizedSearchTerm = searchTerm.trim().toLowerCase();

    // Filter products based on criteria
    filteredProducts = allProducts.filter(card => {
        const nameElement = card.querySelector('.product-name');
        const name = nameElement ? nameElement.textContent.trim().toLowerCase() : '';
        const category = card.getAttribute('data-category') || '';
        const brand = card.getAttribute('data-brand') || '';

        const matchesSearch = !normalizedSearchTerm || name.includes(normalizedSearchTerm);
        const matchesCategory = !categoryFilter || category === categoryFilter;
        const matchesBrand = !brandFilter || brand === brandFilter;
        const matchesClassification = !classificationFilter || card.getAttribute('data-classification') === classificationFilter;

        return matchesSearch && matchesCategory && matchesBrand && matchesClassification;
    });

    // Hide all products first
    allProducts.forEach(p => p.style.display = 'none');

    // If no products match, show "No items found" message
    if (filteredProducts.length === 0) {
        showNoProductsMessage(productsGrid, searchTerm);
    } else {
        // Remove any existing "no products" message
        const existingMessage = productsGrid.querySelector('.no-products-message');
        if (existingMessage) {
            existingMessage.remove();
        }

        // Show filtered products immediately
        filteredProducts.forEach(p => p.style.display = 'block');
        currentPage = 1;
        paginateProducts();
    }
}
function showNoProductsMessage(container, searchTerm = '') {
    // Remove any existing message first
    const existingMessage = container.querySelector('.no-products-message');
    if (existingMessage) {
        existingMessage.remove();
    }

    // Create the "no items found" message
    const messageDiv = document.createElement('div');
    messageDiv.className = 'no-products-message d-flex flex-column align-items-center justify-content-center';
    messageDiv.style.cssText = `
        grid-column: 1 / -1;
        text-align: center;
        padding: 3rem;
        color: #6c757d;
        background: #f8f9fa;
        border-radius: 10px;
        margin: 1.5rem 0;
        min-height: 250px;
    `;

    let message = '';
    if (searchTerm && searchTerm.trim() !== '') {
        message = `No products found for "${searchTerm}"`;
    } else {
        message = 'No products found with the selected filters';
    }

    messageDiv.innerHTML = `
        <div class="mb-4 opacity-50">
            <i class="fas fa-search" style="font-size: 2.5rem;"></i>
        </div>
        <h5 class="mb-4 fw-normal">${message}</h5>
        <button onclick="clearAllFilters()" class="btn btn-outline-primary px-4 py-2" style="font-size: 1rem;">
            <i class="fas fa-broom me-2 mt-2" style="font-size: 2rem;"></i> Clear All Filters
        </button>
    `;

    container.appendChild(messageDiv);
}

function clearAllFilters() {
    const searchInput = document.getElementById('productSearch');
    const categoryFilter = document.getElementById('categoryFilter');
    const brandFilter = document.getElementById('brandFilter');

    if (searchInput) searchInput.value = '';
    if (categoryFilter) categoryFilter.value = '';
    if (brandFilter) brandFilter.value = '';

    filterProducts();
    showToast('All filters cleared', 'info');
}

//Cart Bulk
function updateQuantityFromInput(productId, inputElement) {
    let newQuantity = parseInt(inputElement.value);

    if (isNaN(newQuantity) || newQuantity < 1) {
        newQuantity = 1;
        inputElement.value = 1;
    }

    // Get max stock from data attribute or from the input's max attribute
    const maxStock = parseInt(inputElement.max) || 9999;

    if (newQuantity > maxStock) {
        newQuantity = maxStock;
        inputElement.value = maxStock;
        showToast(`Maximum stock available is ${maxStock}`, 'warning');
    }

    updateQuantity(productId, newQuantity);
}

function validateQuantity(productId, inputElement) {
    let value = parseInt(inputElement.value);

    if (isNaN(value) || value < 1) {
        value = 1;
        inputElement.value = 1;
        updateQuantity(productId, 1);
    }
}

function handleQuantityKeydown(event, productId, inputElement) {
    if (event.key === 'Enter') {
        event.preventDefault();
        updateQuantityFromInput(productId, inputElement);
        inputElement.blur(); // Remove focus after pressing Enter
    }

    if (event.key === 'Escape') {
        event.preventDefault();
        inputElement.blur();
    }

    // Allow: backspace, delete, tab, escape, enter, arrows
    if ([46, 8, 9, 27, 13, 37, 38, 39, 40].includes(event.keyCode) ||
        // Allow: Ctrl+A, Ctrl+C, Ctrl+V, Ctrl+X
        (event.keyCode === 65 && event.ctrlKey === true) ||
        (event.keyCode === 67 && event.ctrlKey === true) ||
        (event.keyCode === 86 && event.ctrlKey === true) ||
        (event.keyCode === 88 && event.ctrlKey === true) ||
        // Allow: home, end, left, right
        (event.keyCode >= 35 && event.keyCode <= 39)) {
        return;
    }

    // Ensure it's a number and prevent decimal point
    if ((event.keyCode < 48 || event.keyCode > 57) && (event.keyCode < 96 || event.keyCode > 105)) {
        event.preventDefault();
    }
}

function incrementQuantity(productId, buttonElement) {
    const inputElement = buttonElement.parentElement.querySelector('.quantity-input');
    let currentValue = parseInt(inputElement.value) || 1;
    const maxStock = parseInt(inputElement.max) || 9999;

    if (currentValue < maxStock) {
        inputElement.value = currentValue + 1;
        updateQuantity(productId, currentValue + 1);
    } else {
        showToast(`Maximum stock available is ${maxStock}`, 'warning');
    }
}

function decrementQuantity(productId, buttonElement) {
    const inputElement = buttonElement.parentElement.querySelector('.quantity-input');
    let currentValue = parseInt(inputElement.value) || 1;

    if (currentValue > 1) {
        inputElement.value = currentValue - 1;
        updateQuantity(productId, currentValue - 1);
    }
}

// ------------------------- Customer & Discount Session Management -------------------------

// Save customer info to session
function saveCustomerInfo() {
    const customerName = document.getElementById('customerName').value || '';
    const customerPhone = document.getElementById('customerPhone').value || '';
    const customerType = document.querySelector('input[name="customerType"]:checked')?.value || 'Regular';

    fetchPost('/POS/SaveCustomerInfo', {
        CustomerName: customerName,
        CustomerPhone: customerPhone,
        CustomerType: customerType
    });
}

// Save discount to session
function saveDiscount() {
    fetchPost('/POS/SaveDiscount', {
        DiscountPercentage: currentDiscountPercentage
    }).then(response => {
        // Don't show toast here - let the calling function handle it
        console.log('Discount saved:', currentDiscountPercentage);
    });
}

// Load customer info from session
function loadCustomerInfo() {
    fetch('/POS/GetCustomerInfo')
        .then(res => res.json())
        .then(data => {
            if (data.success) {
                // Set customer info inputs
                const customerNameInput = document.getElementById('customerName');
                const customerPhoneInput = document.getElementById('customerPhone');
                const discountInput = document.getElementById('discountPercentage');

                if (customerNameInput && data.customerName) {
                    customerNameInput.value = data.customerName;
                }
                if (customerPhoneInput && data.customerPhone) {
                    customerPhoneInput.value = data.customerPhone;
                }
                
                // Restore Customer Type selection
                if (data.customerType) {
                    const radio = document.querySelector(`input[name="customerType"][value="${data.customerType}"]`);
                    if (radio) radio.checked = true;
                }

                // Set discount - IMPORTANT: Update both variable and UI
                if (data.discountPercentage > 0) {
                    currentDiscountPercentage = data.discountPercentage;
                    if (discountInput) {
                        discountInput.value = data.discountPercentage;
                    }
                    // Update cart display with discount
                    updateCartDisplayWithDiscount();
                } else {
                    // If no discount, still update cart display
                    updateCartDisplayWithDiscount();
                }
            }
        })
        .catch(err => {
            console.error('Error loading customer info:', err);
        });
}

// Update the applyDiscount function to save to session
function applyDiscount() {
    const discountInput = document.getElementById('discountPercentage');
    const discount = parseFloat(discountInput.value) || 0;

    if (discount < 0 || discount > 100) {
        showToast('Please enter a valid discount percentage between 0 and 100', 'error');
        return;
    }

    currentDiscountPercentage = discount;
    updateCartDisplayWithDiscount();
    saveDiscount(); // Save to session
    showToast(`Discount of ${discount}% applied`, 'success');
}

function applyDiscountFromInput() {
    const discountInput = document.getElementById('discountPercentage');
    const discount = parseFloat(discountInput.value) || 0;

    if (discount < 0 || discount > 100) {
        showToast('Please enter a valid discount percentage between 0 and 100', 'error');
        discountInput.value = currentDiscountPercentage; // Reset to previous value
        return;
    }

    currentDiscountPercentage = discount;
    updateCartDisplayWithDiscount();
    saveDiscount();

    if (discount > 0) {
        showToast(`Discount of ${discount}% applied`, 'success');
    }
}

// Update the clearDiscount function to clear from session
function clearDiscount() {
    currentDiscountPercentage = 0;
    document.getElementById('discountPercentage').value = '';
    fetchPost('/POS/SaveDiscount', {
        DiscountPercentage: 0
    });
    updateCartDisplayWithDiscount();
    showToast('Discount cleared', 'info');
}

// Add input event listeners for customer info
document.addEventListener('DOMContentLoaded', function () {
    // Load customer info on page load
    loadCustomerInfo();

    // Auto-save customer info when inputs change
    const customerNameInput = document.getElementById('customerName');
    const customerPhoneInput = document.getElementById('customerPhone');

    if (customerNameInput) {
        customerNameInput.addEventListener('input', saveCustomerInfo);
        customerNameInput.addEventListener('blur', saveCustomerInfo);
    }

    if (customerPhoneInput) {
        customerPhoneInput.addEventListener('input', saveCustomerInfo);
        customerPhoneInput.addEventListener('blur', saveCustomerInfo);
    }

    // Add discount input listener
    let discountDebounceTimer;
    const discountInput = document.getElementById('discountPercentage');
    if (discountInput) {
        discountInput.addEventListener('input', function () {
            clearTimeout(discountDebounceTimer);
            discountDebounceTimer = setTimeout(() => {
                const discount = parseFloat(this.value) || 0;
                if (discount >= 0 && discount <= 100 && discount !== currentDiscountPercentage) {
                    currentDiscountPercentage = discount;
                    updateCartDisplayWithDiscount();
                    saveDiscount();
                }
            }, 500); // Wait 500ms after user stops typing
        });

        discountInput.addEventListener('change', function () {
            const discount = parseFloat(this.value) || 0;
            if (discount < 0 || discount > 100) {
                showToast('Please enter a valid discount percentage between 0 and 100', 'error');
                this.value = currentDiscountPercentage; // Reset to previous value
                return;
            }

            if (discount !== currentDiscountPercentage) {
                applyDiscountFromInput();
            }
        });
    }

    // Add debouncing for better performance
    let saveTimeout;
    function debouncedSaveCustomerInfo() {
        clearTimeout(saveTimeout);
        saveTimeout = setTimeout(saveCustomerInfo, 500);
    }

    if (customerNameInput) {
        customerNameInput.addEventListener('input', debouncedSaveCustomerInfo);
    }
    if (customerPhoneInput) {
        customerPhoneInput.addEventListener('input', debouncedSaveCustomerInfo);
    }
});


// ------------------------- Initialize -------------------------
document.addEventListener('DOMContentLoaded', function () {
    initializePOS();
    setupEventListeners();
    updateCartDisplay();

    // Initialize products with empty state check
    filteredProducts = [];
    currentPage = 1;

    // Check if there are any products initially
    const allProducts = Array.from(document.querySelectorAll('.product-card'));
    if (allProducts.length === 0) {
        showNoProductsMessage(document.getElementById('productsGrid'));
    } else {
        paginateProducts();
    }

    fetchTransactionHistory();
    checkPendingPayment();
});

// ------------------------- Keyboard Shortcuts -------------------------
document.addEventListener('keydown', function (e) {
    if (e.key === 'F1') {
        e.preventDefault();
        document.getElementById('productSearch')?.focus();
    }
    if (e.key === 'F2') {
        e.preventDefault();
        document.getElementById('customerName')?.focus();
    }
    if (e.key === 'F3') {
        e.preventDefault();
        showOrderConfirmation();
    }
    if (e.key === 'Escape') {
        const searchInput = document.getElementById('productSearch');
        if (searchInput) {
            searchInput.value = '';
            filterProducts('');
        }
    }
});

document.addEventListener('keydown', function (e) {
    // F4 to focus on the first quantity field (you can customize this)
    if (e.key === 'F4') {
        e.preventDefault();
        const firstQuantityInput = document.querySelector('.quantity-input');
        if (firstQuantityInput) {
            firstQuantityInput.focus();
            firstQuantityInput.select();
        }
    }

    // Tab navigation for quantity fields
    if (e.key === 'Tab' && document.activeElement.classList.contains('quantity-input')) {
        const currentInput = document.activeElement;
        const allInputs = Array.from(document.querySelectorAll('.quantity-input'));
        const currentIndex = allInputs.indexOf(currentInput);

        if (e.shiftKey && currentIndex > 0) {
            e.preventDefault();
            allInputs[currentIndex - 1].focus();
            allInputs[currentIndex - 1].select();
        } else if (!e.shiftKey && currentIndex < allInputs.length - 1) {
            e.preventDefault();
            allInputs[currentIndex + 1].focus();
            allInputs[currentIndex + 1].select();
        }
    }
});

// Optional: Add a "Quick Edit" mode that highlights all quantity fields
function enableQuickEditMode() {
    const inputs = document.querySelectorAll('.quantity-input');
    inputs.forEach(input => {
        input.style.backgroundColor = '#fffde7';
        input.style.borderColor = '#f39c12';
        input.addEventListener('focus', function () {
            this.select();
        });
    });
    showToast('Quick edit mode enabled. Click any quantity to edit.', 'info');
}

// Optional: Add this to your existing updateQuantity function for real-time validation
function updateQuantity(productId, newQuantity) {
    if (newQuantity < 0) return;

    fetchPost('/POS/UpdateCartItem', { ProductId: productId, Quantity: newQuantity })
        .then(data => {
            if (data.success) {
                updateCartDisplay(); // This will update all buttons
            } else {
                showToast(data.message || 'Failed to update quantity', 'error');
            }
        });
}