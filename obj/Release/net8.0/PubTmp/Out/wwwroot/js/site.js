$(document).ready(function () {
	const $sidebar = $('#sidebar');
	const $overlay = $('<div class="sidebar-overlay"></div>').appendTo('body');

	$('#sidebarToggle').on('click', function () {
		$sidebar.toggleClass('show');
		$overlay.toggleClass('show');
	});

	$overlay.on('click', function () {
		$sidebar.removeClass('show');
		$overlay.removeClass('show');
	});

	(function () {
		const sidebar = document.getElementById('sidebar');
		const toggle = document.getElementById('sidebarToggle');
		if (toggle && sidebar) {
			toggle.addEventListener('click', function () {
				sidebar.classList.toggle('collapsed');
			});
		}

		// Theme toggle with localStorage
		const themeToggle = document.getElementById('themeToggle');
		const root = document.documentElement;
		const stored = localStorage.getItem('theme');
		if (stored === 'dark') {
			root.setAttribute('data-bs-theme', 'dark');
			if (themeToggle) themeToggle.checked = true;
		}
		if (themeToggle) {
			themeToggle.addEventListener('change', function () {
				const dark = themeToggle.checked;
				root.setAttribute('data-bs-theme', dark ? 'dark' : 'light');
				localStorage.setItem('theme', dark ? 'dark' : 'light');
			});
		}
	})();
});
