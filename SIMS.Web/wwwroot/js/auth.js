// SIMS — Graphite Auth Controls
(() => {
    'use strict';

    document.addEventListener('DOMContentLoaded', () => {
        document.querySelectorAll('[data-password-toggle]').forEach(button => {
            button.addEventListener('click', () => {
                const input = document.getElementById(button.dataset.passwordToggle);
                if (!input) return;
                const show = input.type === 'password';
                input.type = show ? 'text' : 'password';
                button.setAttribute('aria-label', show ? 'Hide password' : 'Show password');
                button.setAttribute('aria-pressed', String(show));
                const icon = button.querySelector('i');
                if (icon) {
                    icon.className = show ? 'bi bi-eye-slash' : 'bi bi-eye';
                }
            });
        });

        const syncAuthTheme = theme => {
            const isLight = theme === 'light';
            const mode = isLight ? 'light' : 'dark';
            document.documentElement.dataset.theme = mode;
            document.documentElement.dataset.bsTheme = mode;
            const metaTheme = document.querySelector('meta[name="theme-color"]');
            if (metaTheme) metaTheme.setAttribute('content', isLight ? '#fafafa' : '#141415');
            document.querySelectorAll('[data-auth-theme-toggle]').forEach(button => {
                button.setAttribute('aria-pressed', String(!isLight));
                button.setAttribute('aria-label', isLight ? 'Switch to dark mode' : 'Switch to light mode');
                const label = button.querySelector('[data-auth-theme-label]');
                if (label) label.textContent = isLight ? 'Dark' : 'Light';
            });
        };

        const currentTheme = document.documentElement.dataset.theme === 'light' ? 'light' : 'dark';
        syncAuthTheme(currentTheme);

        document.querySelectorAll('[data-auth-theme-toggle]').forEach(button => {
            button.addEventListener('click', () => {
                const next = document.documentElement.dataset.theme === 'light' ? 'dark' : 'light';
                syncAuthTheme(next);
                try { localStorage.setItem('sims-theme', next); } catch { /* ignore */ }
            });
        });

        const summary = document.querySelector('.validation-summary-errors');
        if (summary) {
            summary.setAttribute('tabindex', '-1');
            summary.focus();
        }

        document.querySelectorAll('form[method="post"]').forEach(form => {
            form.addEventListener('submit', event => {
                if (event.defaultPrevented) return;
                if (window.jQuery && typeof window.jQuery(form).valid === 'function' && !window.jQuery(form).valid()) {
                    return;
                }
                const submitBtn = form.querySelector('button[type="submit"]');
                if (submitBtn && !submitBtn.disabled) {
                    submitBtn.setAttribute('aria-busy', 'true');
                    submitBtn.disabled = true;
                }
            });
        });
    });
})();
