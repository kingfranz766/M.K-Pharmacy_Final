document.addEventListener('DOMContentLoaded', function () {
    const editBtn = document.getElementById('editBtn');
    const saveBtn = document.getElementById('saveBtn');
    const cancelBtn = document.getElementById('cancelBtn');
    const editActions = document.getElementById('editActions');

    // Only select inputs that are not email
    const inputs = document.querySelectorAll('#profileForm input:not([type="email"])');

    editBtn.addEventListener('click', () => {
        inputs.forEach(input => input.removeAttribute('readonly'));
        editBtn.classList.add('d-none');
        editActions.classList.remove('d-none');
    });

    cancelBtn.addEventListener('click', () => {
        inputs.forEach(input => {
            input.value = input.getAttribute('value');
            input.setAttribute('readonly', 'readonly');
        });
        editActions.classList.add('d-none');
        editBtn.classList.remove('d-none');
    });

    saveBtn.addEventListener('click', () => {
        inputs.forEach(input => input.setAttribute('readonly', 'readonly'));
        editActions.classList.add('d-none');
        editBtn.classList.remove('d-none');
    });
});
