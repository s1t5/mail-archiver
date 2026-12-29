// Automatische Erkennung von aktiven Navbar-Elementen
document.addEventListener('DOMContentLoaded', function() {
    const currentPath = window.location.pathname;
    const navLinks = document.querySelectorAll('.navbar-nav .nav-link');
    
    navLinks.forEach(link => {
        const href = link.getAttribute('href');
        if (currentPath === href) {
            link.classList.add('active');
        }
    });
    
    // Mobile Menu Toggle Click Outside to Close
    const navbarToggler = document.querySelector('.navbar-toggler');
    const navbarCollapse = document.querySelector('.navbar-collapse');
    
    if (navbarToggler && navbarCollapse) {
        // Close menu when clicking outside
        document.addEventListener('click', function(event) {
            const isClickInsideNavbar = navbarToggler.contains(event.target) || navbarCollapse.contains(event.target);
            
            if (!isClickInsideNavbar && navbarCollapse.classList.contains('show')) {
                const bsCollapse = new bootstrap.Collapse(navbarCollapse, {
                    toggle: false
                });
                bsCollapse.hide();
            }
        });
    }
    
    // Tooltips aktivieren
    const tooltipTriggerList = document.querySelectorAll('[data-bs-toggle="tooltip"]');
    [...tooltipTriggerList].map(tooltipTriggerEl => new bootstrap.Tooltip(tooltipTriggerEl));
    
    // Auto-Dismiss für dismissible Alerts nach 5 Sekunden (außer persistent Alerts)
    setTimeout(() => {
        const alerts = document.querySelectorAll('.alert.alert-dismissible:not(.alert-persistent)');
        alerts.forEach(alert => {
            const bsAlert = new bootstrap.Alert(alert);
            bsAlert.close();
        });
    }, 5000);
    
    // Theme Toggle Funktionalität
    const themeToggle = document.getElementById('theme-toggle');
    const currentTheme = document.documentElement.getAttribute('data-theme') === 'dark'
        ? 'dark'
        : (localStorage.getItem('theme') || (window.matchMedia('(prefers-color-scheme: dark)').matches ? 'dark' : 'light'));
    
    if (themeToggle) {
        themeToggle.innerHTML = currentTheme === 'dark' ? '<i class="bi bi-sun"></i>' : '<i class="bi bi-moon"></i>';
        themeToggle.addEventListener('click', function() {
            const newTheme = document.documentElement.getAttribute('data-theme') === 'dark' ? 'light' : 'dark';
            
            if (newTheme === 'dark') {
                document.documentElement.setAttribute('data-theme', 'dark');
            } else {
                document.documentElement.removeAttribute('data-theme');
            }
            localStorage.setItem('theme', newTheme);
            
            // Aktualisiere das Icon
            this.innerHTML = newTheme === 'dark' ? '<i class="bi bi-sun"></i>' : '<i class="bi bi-moon"></i>';
        });
    }

    // Dropdowns in horizontal scrollenden Tabellen (z.B. Postfachübersicht) würden
    // sonst vom Scroll-Container abgeschnitten. Die feste Popper-Strategie löst das
    // Menü aus dem Container, ohne das Scrollen der Tabelle zu beeinträchtigen.
    // Die sticky-Aktionsspalte schafft mit position: sticky und z-index: 1 einen
    // Stapelkontext: Das fixed positionierte Menü bleibt in ihm gefangen, und die
    // sticky-Zellen der folgenden Zeilen haben dasselbe z-index und werden später
    // im DOM gezeichnet, damit verdecken sie das Menü. Solange das Menü offen ist,
    // wird die offene Zelle über die Zeilen darunter gehoben.
    document.querySelectorAll('.table-responsive [data-bs-toggle="dropdown"]').forEach(function(toggle) {
        bootstrap.Dropdown.getOrCreateInstance(toggle, {
            popperConfig: { strategy: 'fixed' }
        });
        var cell = toggle.closest('td, th');
        if (!cell) {
            return;
        }
        toggle.addEventListener('show.bs.dropdown', function() {
            cell.classList.add('dropdown-cell-open');
        });
        toggle.addEventListener('hidden.bs.dropdown', function() {
            cell.classList.remove('dropdown-cell-open');
        });
    });
});

// Funktion zum Formatieren von Dateigröße
function formatFileSize(bytes) {
    if (bytes === 0) return '0 Bytes';
    
    const sizes = ['Bytes', 'KB', 'MB', 'GB', 'TB'];
    const i = Math.floor(Math.log(bytes) / Math.log(1024));
    
    return parseFloat((bytes / Math.pow(1024, i)).toFixed(2)) + ' ' + sizes[i];
}

// Bestätigungsdialog für gefährliche Aktionen
function confirmAction(message) {
    return confirm(message || 'Sind Sie sicher, dass Sie diese Aktion ausführen möchten?');
}

// Datum-Formatter
function formatDate(dateString) {
    const date = new Date(dateString);
    return date.toLocaleDateString('de-DE', {
        day: '2-digit',
        month: '2-digit',
        year: 'numeric',
        hour: '2-digit',
        minute: '2-digit'
    });
}
