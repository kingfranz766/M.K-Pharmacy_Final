// must be global and defined before reCAPTCHA script loads
window.onCaptchaLoad = function () {
    const placeholder = document.getElementById('captcha-placeholder');
    const container = document.getElementById('captcha-container');

    try {
        // render explicitly into the container
        grecaptcha.render('captcha-container', {
            'sitekey': '6Lcq1wksAAAAAIjfgq47_RE7RO2s_wggZcFhbEIO'
            // optional: add 'callback' if you want to handle token client-side
        });

        // swap UI
        if (placeholder) placeholder.classList.add('d-none');
        if (container) container.classList.remove('d-none');
    } catch (err) {
        console.error('reCAPTCHA render error:', err);
        if (placeholder) {
            placeholder.innerHTML = '<div class="text-danger small">Captcha failed to load. Try reloading the page.</div>';
        }
    }
};

// fallback: if grecaptcha doesn't show after X seconds, show a friendly message
setTimeout(function () {
    const container = document.getElementById('captcha-container');
    const placeholder = document.getElementById('captcha-placeholder');

    // if grecaptcha hasn't rendered mark it as slow/failed
    if ((!window.grecaptcha || !container || container.innerHTML.trim().length === 0) && placeholder) {
        placeholder.innerHTML = '<div class="text-danger small">Captcha is taking longer than usual to load. Please refresh the page.</div>';
    }
}, 8000);