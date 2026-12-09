// SIMS — Graphite Workspace Navigation, Command Palette, Gradebook Status & Sortable Ledgers
(() => {
    'use strict';
    const normalize = value => String(value).normalize('NFD').replace(/[\u0300-\u036f]/g, '')
        .replace(/đ/g, 'd').replace(/Đ/g, 'D').toLocaleLowerCase('en').trim();
    const cellText = cell => cell?.textContent.replace(/\s+/g, ' ').trim() || '';
    const debounce = (fn, ms) => {
        let timer = 0;
        return (...args) => {
            window.clearTimeout(timer);
            timer = window.setTimeout(() => fn(...args), ms);
        };
    };

    document.addEventListener('DOMContentLoaded', () => {
        // 1. Dark-First Theme Switcher (Default: dark graphite; light when stored)
        const syncThemeUI = theme => {
            const isLight = theme === 'light';
            const mode = isLight ? 'light' : 'dark';
            document.documentElement.dataset.theme = mode;
            document.documentElement.dataset.bsTheme = mode;
            const metaTheme = document.querySelector('meta[name="theme-color"]');
            if (metaTheme) metaTheme.setAttribute('content', isLight ? '#fafafa' : '#141415');
            document.querySelectorAll('[data-theme-toggle]').forEach(btn => {
                btn.setAttribute('aria-pressed', String(!isLight));
                btn.setAttribute('aria-label', isLight ? 'Switch to dark mode' : 'Switch to light mode');
                const label = btn.querySelector('.theme-toggle-label');
                if (label) label.textContent = isLight ? 'Dark' : 'Light';
            });
        };

        const applyTheme = theme => {
            syncThemeUI(theme);
            try { localStorage.setItem('sims-theme', theme); } catch { /* ignore */ }
        };

        const initialTheme = document.documentElement.dataset.theme === 'light' ? 'light' : 'dark';
        syncThemeUI(initialTheme);

        document.querySelectorAll('[data-theme-toggle]').forEach(btn => {
            btn.addEventListener('click', () => {
                const next = document.documentElement.dataset.theme === 'light' ? 'dark' : 'light';
                applyTheme(next);
            });
        });

        // 2. Adaptive Sidebar Navigation
        const sidebar = document.getElementById('app-sidebar');
        const navToggle = document.querySelector('[data-sidebar-toggle]');
        const navCloseButtons = document.querySelectorAll('[data-sidebar-close]');
        const collapseBtn = document.querySelector('[data-sidebar-collapse]');

        try {
            if (localStorage.getItem('sims-sidebar-collapsed') === 'true' && window.innerWidth >= 992) {
                document.body.classList.add('sidebar-collapsed');
                collapseBtn?.setAttribute('aria-pressed', 'true');
            }
        } catch { /* ignore */ }

        collapseBtn?.addEventListener('click', () => {
            const collapsed = document.body.classList.toggle('sidebar-collapsed');
            collapseBtn.setAttribute('aria-pressed', String(collapsed));
            try { localStorage.setItem('sims-sidebar-collapsed', String(collapsed)); } catch { /* ignore */ }
        });

        const setNavigation = open => {
            document.body.classList.toggle('sidebar-open', open);
            navToggle?.setAttribute('aria-expanded', String(open));
            navToggle?.setAttribute('aria-label', open ? 'Close navigation' : 'Open navigation');
            if (sidebar) sidebar.inert = !open && window.innerWidth < 992;
            if (open) sidebar?.querySelector('a')?.focus();
        };

        if (sidebar && navToggle) {
            sidebar.inert = window.innerWidth < 992;
            navToggle.addEventListener('click', () => setNavigation(!document.body.classList.contains('sidebar-open')));
            navCloseButtons.forEach(button => button.addEventListener('click', () => { setNavigation(false); navToggle.focus(); }));
            sidebar.addEventListener('keydown', event => {
                if (event.key !== 'Tab' || !document.body.classList.contains('sidebar-open')) return;
                const focusable = [...sidebar.querySelectorAll('a[href], button:not([disabled])')];
                const first = focusable[0], last = focusable.at(-1);
                if (event.shiftKey && document.activeElement === first) { event.preventDefault(); last?.focus(); }
                else if (!event.shiftKey && document.activeElement === last) { event.preventDefault(); first?.focus(); }
            });
            window.matchMedia('(min-width: 992px)').addEventListener('change', () => setNavigation(false));
        }

        document.querySelectorAll('.sidebar-link.active').forEach(link => link.setAttribute('aria-current', 'page'));

        // 3. Command Palette (Ctrl + K)
        const searchModal = document.getElementById('page-search');
        const pageSearch = document.getElementById('page-search-input');
        const pageResults = document.getElementById('page-search-results');
        if (searchModal && pageSearch && pageResults) {
            let activeIndex = 0;

            document.querySelectorAll('.sidebar-navigation .sidebar-link').forEach(link => {
                const result = document.createElement('a');
                result.href = link.href;
                result.append(link.querySelector('i').cloneNode(true));
                const label = document.createElement('span');
                label.textContent = link.querySelector('span').textContent;
                result.append(label);
                const arrow = document.createElement('i');
                arrow.className = 'bi bi-arrow-return-left';
                arrow.setAttribute('aria-hidden', 'true');
                result.append(arrow);
                pageResults.append(result);
            });

            const themeAction = document.createElement('button');
            themeAction.type = 'button';
            themeAction.innerHTML = '<i class="bi bi-circle-half" aria-hidden="true"></i><span>Switch light or dark theme</span><i class="bi bi-arrow-return-left" aria-hidden="true"></i>';
            themeAction.addEventListener('click', () => {
                const next = document.documentElement.dataset.theme === 'light' ? 'dark' : 'light';
                applyTheme(next);
                window.bootstrap?.Modal.getInstance(searchModal)?.hide();
            });
            pageResults.append(themeAction);

            const visibleItems = () => Array.from(pageResults.querySelectorAll('a:not([hidden]), button:not([hidden])'));

            const updateSelection = () => {
                const items = visibleItems();
                items.forEach((item, idx) => item.classList.toggle('is-selected', idx === activeIndex));
            };

            const applyPageSearch = () => {
                let count = 0;
                const query = normalize(pageSearch.value);
                pageResults.querySelectorAll('a, button').forEach(item => {
                    const match = normalize(item.textContent).includes(query);
                    item.hidden = !match;
                    if (match) count++;
                });
                activeIndex = 0;
                updateSelection();
                searchModal.querySelector('.search-no-results').hidden = count > 0;
            };

            pageSearch.addEventListener('input', applyPageSearch);
            pageSearch.addEventListener('keydown', event => {
                const items = visibleItems();
                if (!items.length) return;
                if (event.key === 'ArrowDown') {
                    event.preventDefault();
                    activeIndex = (activeIndex + 1) % items.length;
                    updateSelection();
                } else if (event.key === 'ArrowUp') {
                    event.preventDefault();
                    activeIndex = (activeIndex - 1 + items.length) % items.length;
                    updateSelection();
                } else if (event.key === 'Enter') {
                    event.preventDefault();
                    if (event.isComposing || event.keyCode === 229) return;
                    (items[activeIndex] || items[0])?.click();
                }
            });
            searchModal.addEventListener('shown.bs.modal', () => { pageSearch.value = ''; applyPageSearch(); pageSearch.focus(); });
        }

        document.addEventListener('keydown', event => {
            if (event.key === 'Escape' && document.body.classList.contains('sidebar-open')) {
                setNavigation(false); navToggle?.focus();
            }
            if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === 'k' && searchModal && window.bootstrap) {
                event.preventDefault();
                window.bootstrap.Modal.getOrCreateInstance(searchModal).toggle();
            }
        });

        // 4. Action-Named Confirmation Modal
        const confirmModalEl = document.getElementById('confirm-action-modal');
        const confirmTitleEl = document.getElementById('confirm-action-title');
        const confirmMessageEl = document.getElementById('confirm-action-message');
        const confirmSubmitBtn = document.getElementById('confirm-action-submit');
        let pendingConfirmForm = null;
        let lastConfirmTrigger = null;

        document.querySelectorAll('form[data-confirm]').forEach(form => {
            form.addEventListener('submit', event => {
                if (form.dataset.confirmed === 'true') return;
                const message = form.dataset.confirm || 'Proceed with this action?';
                const actionLabel = form.dataset.confirmLabel || 'Delete record';
                if (confirmModalEl && confirmMessageEl && confirmSubmitBtn && window.bootstrap) {
                    event.preventDefault();
                    pendingConfirmForm = form;
                    lastConfirmTrigger = document.activeElement;
                    if (confirmTitleEl) confirmTitleEl.textContent = actionLabel;
                    confirmMessageEl.textContent = message;
                    confirmSubmitBtn.textContent = actionLabel;
                    window.bootstrap.Modal.getOrCreateInstance(confirmModalEl).show();
                } else if (!window.confirm(message)) {
                    event.preventDefault();
                }
            });
        });

        confirmSubmitBtn?.addEventListener('click', () => {
            if (!pendingConfirmForm) return;
            pendingConfirmForm.dataset.confirmed = 'true';
            pendingConfirmForm.requestSubmit ? pendingConfirmForm.requestSubmit() : pendingConfirmForm.submit();
        });

        confirmModalEl?.addEventListener('hidden.bs.modal', () => {
            if (lastConfirmTrigger && typeof lastConfirmTrigger.focus === 'function') {
                lastConfirmTrigger.focus();
            }
        });

        // 5. Form UX: Unsaved Changes Guard, Error Summary Focus & In-Flight Submit Lock
        let hasUnsavedChanges = false;
        const unsavedIndicator = document.querySelector('[data-unsaved-indicator]');
        const markUnsaved = state => {
            hasUnsavedChanges = state;
            if (unsavedIndicator) unsavedIndicator.hidden = !state;
        };

        document.querySelectorAll('main form[method="post"]').forEach(form => {
            if (!form.hasAttribute('data-confirm')) {
                form.addEventListener('input', () => markUnsaved(true));
                form.addEventListener('change', () => markUnsaved(true));
            }
            form.addEventListener('submit', event => {
                if (event.defaultPrevented) return;
                if (window.jQuery && typeof window.jQuery(form).valid === 'function' && !window.jQuery(form).valid()) {
                    return;
                }
                markUnsaved(false);
                const submitBtn = form.querySelector('button[type="submit"]');
                if (submitBtn && !submitBtn.disabled) {
                    submitBtn.setAttribute('aria-busy', 'true');
                    submitBtn.disabled = true;
                }
            });
        });

        window.addEventListener('beforeunload', event => {
            if (hasUnsavedChanges) {
                event.preventDefault();
                event.returnValue = '';
            }
        });

        const errorSummary = document.querySelector('.validation-summary-errors');
        if (errorSummary) {
            errorSummary.setAttribute('tabindex', '-1');
            errorSummary.focus();
        }

        // 6. Date & Clipboard Helpers
        document.querySelectorAll('[data-local-date]').forEach(element => {
            element.textContent = new Intl.DateTimeFormat('en-GB', { day: 'numeric', month: 'short', year: 'numeric' }).format(new Date());
        });

        document.querySelectorAll('[data-copy]').forEach(button => {
            button.addEventListener('click', async () => {
                const value = button.dataset.copy;
                if (!value || !navigator.clipboard) return;
                try {
                    await navigator.clipboard.writeText(value);
                    const original = button.innerHTML;
                    button.innerHTML = '<i class="bi bi-check2" aria-hidden="true"></i> Copied';
                    window.setTimeout(() => { button.innerHTML = original; }, 1600);
                } catch { /* ignore */ }
            });
        });

        // 7. Live Gradebook Status & Transform-Driven Progress Bar
        const gradeInputs = Array.from(document.querySelectorAll('.grade-input'));
        const gradebookCountEl = document.querySelector('[data-gradebook-count]');
        const gradebookPctEl = document.querySelector('[data-gradebook-pct]');
        const gradebookFillEl = document.querySelector('[data-gradebook-fill]');

        const updateGradebookProgress = () => {
            if (!gradeInputs.length) return;
            const total = gradeInputs.length;
            const validGraded = gradeInputs.filter(input => {
                const raw = input.value.trim();
                if (raw === '') return false;
                const val = Number(raw);
                return !Number.isNaN(val) && val >= 0 && val <= 10;
            }).length;
            const ratio = validGraded / total;
            const pct = Math.round(ratio * 100);
            if (gradebookCountEl) gradebookCountEl.textContent = `${validGraded} / ${total}`;
            if (gradebookPctEl) gradebookPctEl.textContent = `${pct}%`;
            if (gradebookFillEl) gradebookFillEl.style.transform = `scaleX(${ratio})`;
        };

        const updateGradePill = input => {
            const pill = input.closest('.grade-entry-cell')?.querySelector('[data-grade-pill]');
            if (!pill) return;
            const raw = input.value.trim();
            if (raw === '') {
                pill.className = 'academic-status academic-status-pending grade-live-pill';
                pill.innerHTML = '<span class="status-dot" aria-hidden="true"></span> Ungraded';
                return;
            }
            const val = Number(raw);
            if (Number.isNaN(val) || val < 0 || val > 10) {
                pill.className = 'academic-status academic-status-failed grade-live-pill';
                pill.innerHTML = '<span class="status-dot" aria-hidden="true"></span> 0–10 only';
            } else if (val >= 8) {
                pill.className = 'academic-status academic-status-distinction grade-live-pill';
                pill.innerHTML = '<span class="status-dot" aria-hidden="true"></span> Distinction';
            } else if (val >= 5) {
                pill.className = 'academic-status academic-status-passed grade-live-pill';
                pill.innerHTML = '<span class="status-dot" aria-hidden="true"></span> Passed';
            } else {
                pill.className = 'academic-status academic-status-failed grade-live-pill';
                pill.innerHTML = '<span class="status-dot" aria-hidden="true"></span> Failed';
            }
        };

        gradeInputs.forEach(input => {
            updateGradePill(input);
            input.addEventListener('input', () => {
                updateGradePill(input);
                updateGradebookProgress();
            });
        });
        updateGradebookProgress();

        // 8. Sortable, Density-Adjustable & Debounced Filterable Data Ledgers
        let compactTables = false;
        try { compactTables = localStorage.getItem('sims-table-density') === 'compact'; } catch { /* ignore */ }

        const syncDensityButtons = () => {
            document.querySelectorAll('main table.table').forEach(tbl => {
                tbl.classList.toggle('table-compact', compactTables);
            });
            document.querySelectorAll('.density-toggle').forEach(btn => {
                btn.setAttribute('aria-pressed', String(compactTables));
                btn.textContent = compactTables ? 'Default rows' : 'Compact rows';
            });
        };

        document.querySelectorAll('main table.table').forEach((table, tableIndex) => {
            if (table.dataset.filter === 'none') return;
            const body = table.tBodies[0];
            const headers = Array.from(table.tHead?.rows[0]?.cells || []);
            if (!body || !headers.length) return;
            const rows = Array.from(body.rows).filter(row => row.cells.length === headers.length && !row.querySelector('[colspan]'));
            if (!rows.length) return;

            const hasFormInputs = rows.some(row => row.querySelector('input, select, textarea'));
            const columns = headers.map((header, index) => ({ index, title: cellText(header), header }))
                .filter(column => !/^(actions?|classroom actions|quick copy|no\.?|#)$/i.test(column.title)
                    && !rows.some(row => row.cells[column.index].querySelector('input, select, textarea, button')));
            if (!columns.length) return;

            if (!hasFormInputs && table.dataset.sortable !== 'none') {
                columns.forEach(col => {
                    col.header.setAttribute('aria-sort', 'none');
                    const sortBtn = document.createElement('button');
                    sortBtn.type = 'button';
                    sortBtn.className = 'table-sort-btn';
                    const textSpan = document.createElement('span');
                    textSpan.textContent = col.title;
                    const icon = document.createElement('i');
                    icon.className = 'bi bi-arrow-down-up';
                    icon.setAttribute('aria-hidden', 'true');
                    sortBtn.append(textSpan, icon);
                    col.header.textContent = '';
                    col.header.append(sortBtn);

                    sortBtn.addEventListener('click', () => {
                        const current = col.header.getAttribute('aria-sort');
                        const next = current === 'ascending' ? 'descending' : 'ascending';
                        columns.forEach(other => {
                            other.header.setAttribute('aria-sort', 'none');
                            const otherIcon = other.header.querySelector('i');
                            if (otherIcon) otherIcon.className = 'bi bi-arrow-down-up';
                        });
                        col.header.setAttribute('aria-sort', next);
                        icon.className = next === 'ascending' ? 'bi bi-sort-down-alt' : 'bi bi-sort-down';
                        const dir = next === 'ascending' ? 1 : -1;
                        rows.sort((a, b) => dir * cellText(a.cells[col.index]).localeCompare(cellText(b.cells[col.index]), 'en', { numeric: true }));
                        rows.forEach(row => body.append(row));
                        body.append(empty);
                    });
                });
            }

            const toolbar = document.createElement('div');
            toolbar.className = 'list-filters';
            const main = document.createElement('div');
            main.className = 'list-filter-main';
            const searchWrapper = document.createElement('div');
            searchWrapper.className = 'list-search-field';
            const searchIcon = document.createElement('i');
            searchIcon.className = 'bi bi-search';
            searchIcon.setAttribute('aria-hidden', 'true');
            const search = document.createElement('input');
            search.type = 'search';
            search.id = `list-${tableIndex}-search`;
            search.placeholder = 'Filter records';
            const searchLabel = document.createElement('label');
            searchLabel.className = 'visually-hidden';
            searchLabel.htmlFor = search.id;
            searchLabel.textContent = 'Filter records in this table';
            searchWrapper.append(searchIcon, searchLabel, search);

            const actions = document.createElement('div');
            actions.className = 'list-filter-actions';
            const count = document.createElement('span');
            count.className = 'list-result-count';
            count.setAttribute('role', 'status');
            count.setAttribute('aria-live', 'polite');
            count.setAttribute('aria-atomic', 'true');

            const densityBtn = document.createElement('button');
            densityBtn.type = 'button';
            densityBtn.className = 'btn btn-outline-secondary btn-sm density-toggle';
            densityBtn.setAttribute('aria-pressed', String(compactTables));
            densityBtn.addEventListener('click', () => {
                compactTables = !compactTables;
                try { localStorage.setItem('sims-table-density', compactTables ? 'compact' : 'comfortable'); } catch { /* ignore */ }
                syncDensityButtons();
            });

            const toggle = document.createElement('button');
            toggle.type = 'button';
            toggle.className = 'btn btn-outline-secondary btn-sm filter-toggle';
            toggle.setAttribute('aria-expanded', 'false');
            toggle.setAttribute('aria-controls', `list-${tableIndex}-advanced`);
            const filterIcon = document.createElement('i');
            filterIcon.className = 'bi bi-sliders2';
            filterIcon.setAttribute('aria-hidden', 'true');
            toggle.append(filterIcon, document.createTextNode(' Filters'));
            actions.append(count, densityBtn, toggle);
            main.append(searchWrapper, actions);

            const chipList = document.createElement('div');
            chipList.className = 'active-filter-chips';
            chipList.hidden = true;

            const advanced = document.createElement('div');
            advanced.id = `list-${tableIndex}-advanced`;
            advanced.className = 'list-advanced-filters';
            advanced.hidden = true;
            const fields = document.createElement('div');
            fields.className = 'row g-3 align-items-end';
            advanced.append(fields);
            toolbar.append(main, chipList, advanced);

            const filters = columns.map(column => {
                const values = [...new Set(rows.map(row => cellText(row.cells[column.index])).filter(Boolean))]
                    .sort((a, b) => a.localeCompare(b, 'en', { numeric: true }));
                const categorical = /department|credits|semester|status|standing/i.test(column.title);
                const control = document.createElement(categorical ? 'select' : 'input');
                control.className = categorical ? 'form-select' : 'form-control';
                control.id = `list-${tableIndex}-${column.index}`;
                if (categorical) {
                    control.add(new Option('All', ''));
                    values.forEach(value => control.add(new Option(value, value)));
                } else {
                    control.type = 'search';
                    control.placeholder = `Filter ${column.title.toLocaleLowerCase('en')}`;
                }
                const wrapper = document.createElement('div');
                wrapper.className = 'col-12 col-sm-6 col-xl-3';
                const label = document.createElement('label');
                label.htmlFor = control.id;
                label.className = 'form-label';
                label.textContent = column.title;
                wrapper.append(label, control);
                fields.append(wrapper);
                return { ...column, control, categorical };
            });

            const reset = document.createElement('button');
            reset.type = 'button';
            reset.className = 'list-clear mt-2';
            reset.textContent = 'Clear filters';
            advanced.append(reset);

            const container = table.closest('.table-responsive') || table;
            container.before(toolbar);
            const empty = document.createElement('tr');
            const emptyCell = document.createElement('td');
            emptyCell.colSpan = headers.length;
            emptyCell.className = 'text-center text-muted py-4';
            emptyCell.textContent = 'No records match the current filters';
            empty.append(emptyCell);
            body.append(empty);

            const renderChips = () => {
                chipList.textContent = '';
                const activeFilters = filters.filter(f => f.control.value.trim() !== '');
                chipList.hidden = activeFilters.length === 0;
                activeFilters.forEach(f => {
                    const chip = document.createElement('button');
                    chip.type = 'button';
                    chip.className = 'filter-chip-btn';
                    chip.setAttribute('aria-label', `Remove filter ${f.title}: ${f.control.value}`);
                    chip.innerHTML = `<span>${f.title}: <strong></strong></span><i class="bi bi-x" aria-hidden="true"></i>`;
                    chip.querySelector('strong').textContent = f.control.value;
                    chip.addEventListener('click', () => {
                        f.control.value = '';
                        apply();
                    });
                    chipList.append(chip);
                });
            };

            const apply = () => {
                const query = normalize(search.value);
                let visible = 0;
                rows.forEach(row => {
                    const matches = columns.some(column => normalize(cellText(row.cells[column.index])).includes(query))
                        && filters.every(filter => {
                            const value = normalize(cellText(row.cells[filter.index]));
                            const expected = normalize(filter.control.value);
                            return !expected || (filter.categorical ? value === expected : value.includes(expected));
                        });
                    row.hidden = !matches;
                    if (matches) visible++;
                });
                empty.hidden = visible > 0;
                count.textContent = `${visible} of ${rows.length}`;
                const selected = filters.filter(filter => filter.control.value).length;
                toggle.lastChild.textContent = selected ? ` Filters (${selected})` : ' Filters';
                renderChips();
            };

            const debouncedApply = debounce(apply, 120);
            toggle.addEventListener('click', () => {
                advanced.hidden = !advanced.hidden;
                toggle.setAttribute('aria-expanded', String(!advanced.hidden));
            });
            search.addEventListener('input', debouncedApply);
            filters.forEach(({ control, categorical }) => {
                control.addEventListener(categorical ? 'change' : 'input', categorical ? apply : debouncedApply);
            });
            reset.addEventListener('click', () => {
                search.value = '';
                filters.forEach(({ control }) => { control.value = ''; });
                apply();
                search.focus();
            });
            toolbar.addEventListener('keydown', event => {
                if (event.key === 'Enter' && event.target.tagName === 'INPUT') event.preventDefault();
            });
            apply();
        });

        syncDensityButtons();
    });
})();
