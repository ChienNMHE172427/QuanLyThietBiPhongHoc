(function (window) {
    'use strict';

    function parseSortValue(raw, type) {
        const val = (raw ?? '').toString().trim();
        if (type === 'number') {
            if (!val) return null;
            const num = parseFloat(val.replace(/,/g, ''));
            return Number.isFinite(num) ? num : null;
        }
        if (type === 'date') {
            if (!val) return null;
            if (/^-?\d+(\.\d+)?$/.test(val)) {
                const ts = Number(val);
                return Number.isFinite(ts) ? ts : null;
            }
            const parsed = Date.parse(val);
            return Number.isFinite(parsed) ? parsed : null;
        }
        return val;
    }

    function compareRows(rowA, rowB, colIndex, type, dir) {
        const cellA = rowA.children[colIndex];
        const cellB = rowB.children[colIndex];
        const rawA = cellA ? (cellA.getAttribute('data-sort-value') ?? cellA.textContent ?? '') : '';
        const rawB = cellB ? (cellB.getAttribute('data-sort-value') ?? cellB.textContent ?? '') : '';

        const valA = parseSortValue(rawA, type);
        const valB = parseSortValue(rawB, type);

        if (type === 'number' || type === 'date') {
            const emptyA = valA === null;
            const emptyB = valB === null;
            if (emptyA && emptyB) return 0;
            if (emptyA) return 1; // Rỗng / NaN luôn xếp cuối
            if (emptyB) return -1;
            return dir === 'asc' ? valA - valB : valB - valA;
        }

        const strA = (valA ?? '').toString();
        const strB = (valB ?? '').toString();
        const emptyA = strA.length === 0;
        const emptyB = strB.length === 0;
        if (emptyA && emptyB) return 0;
        if (emptyA) return 1;
        if (emptyB) return -1;

        const cmp = strA.localeCompare(strB, 'vi', { numeric: true, sensitivity: 'base' });
        return dir === 'asc' ? cmp : -cmp;
    }

    function ensureSortIcon(th) {
        let icon = th.querySelector('.sort-icon');
        if (!icon) {
            icon = document.createElement('i');
            icon.className = 'bx bx-sort-alt-2 sort-icon ms-1 text-muted';
            th.appendChild(icon);
        }
        return icon;
    }

    function getPaginationPages(currentPage, totalPages) {
        if (totalPages <= 7) {
            const pages = [];
            for (let i = 1; i <= totalPages; i++) pages.push(i);
            return pages;
        }
        const pages = [1];
        const start = Math.max(2, currentPage - 1);
        const end = Math.min(totalPages - 1, currentPage + 1);
        if (start > 2) pages.push('...');
        for (let i = start; i <= end; i++) pages.push(i);
        if (end < totalPages - 1) pages.push('...');
        pages.push(totalPages);
        return pages;
    }

    function initTable(tableOrSelector, options) {
        const table = typeof tableOrSelector === 'string'
            ? document.querySelector(tableOrSelector)
            : tableOrSelector;

        if (!table) {
            return {
                refresh: function () { },
                resetPage: function () { },
                setFilter: function () { },
                getVisibleCount: function () { return 0; }
            };
        }

        const opts = Object.assign({
            pageSize: 10,
            filterFn: null,
            paginationContainer: null
        }, options || {});

        const tbody = table.tBodies[0];
        if (!tbody) {
            return {
                refresh: function () { },
                resetPage: function () { },
                setFilter: function () { },
                getVisibleCount: function () { return 0; }
            };
        }

        // Resolve pagination wrapper
        let pagContainer = null;
        if (opts.paginationContainer) {
            pagContainer = typeof opts.paginationContainer === 'string'
                ? document.querySelector(opts.paginationContainer)
                : opts.paginationContainer;
        }
        if (!pagContainer) {
            const hostParent = table.closest('.table-responsive') || table;
            const existingSibling = hostParent.nextElementSibling;
            if (existingSibling && existingSibling.classList.contains('cems-pagination-wrapper')) {
                pagContainer = existingSibling;
            } else {
                pagContainer = document.createElement('div');
                pagContainer.className = 'cems-pagination-wrapper d-flex flex-wrap justify-content-between align-items-center gap-2 px-3 py-2 border-top bg-white small';
                hostParent.insertAdjacentElement('afterend', pagContainer);
            }
        }

        // Reuse state if re-initialized on the same table (e.g. after AJAX tbody update)
        const state = table._cemsState || {
            currentPage: 1,
            sortColIndex: -1,
            sortDir: 'asc',
            filterFn: opts.filterFn,
            pageSize: opts.pageSize
        };
        state.pageSize = opts.pageSize > 0 ? opts.pageSize : 10;
        if (typeof opts.filterFn === 'function') {
            state.filterFn = opts.filterFn;
        }
        table._cemsState = state;

        function getDataRows() {
            return Array.from(tbody.querySelectorAll('tr')).filter(function (tr) {
                if (tr.hasAttribute('data-empty-row')) return false;
                if (tr.children.length === 1 && tr.children[0].hasAttribute('colspan')) return false;
                return true;
            });
        }

        function getEmptyRows() {
            return Array.from(tbody.querySelectorAll('tr')).filter(function (tr) {
                return tr.hasAttribute('data-empty-row') ||
                    (tr.children.length === 1 && tr.children[0].hasAttribute('colspan'));
            });
        }

        function updateHeaderIcons() {
            const headers = table.querySelectorAll('thead th.sortable-col');
            headers.forEach(function (th) {
                const icon = ensureSortIcon(th);
                if (th.cellIndex === state.sortColIndex) {
                    icon.className = state.sortDir === 'asc'
                        ? 'bx bx-up-arrow-alt sort-icon ms-1 text-primary'
                        : 'bx bx-down-arrow-alt sort-icon ms-1 text-primary';
                } else {
                    icon.className = 'bx bx-sort-alt-2 sort-icon ms-1 text-muted';
                }
            });
        }

        function applySortIfNeeded() {
            if (state.sortColIndex < 0) return;
            const header = Array.from(table.querySelectorAll('thead th'))
                .find(function (th) { return th.cellIndex === state.sortColIndex; });
            if (!header) return;

            const sortType = header.getAttribute('data-sort-type') || 'text';
            const rows = getDataRows();
            rows.sort(function (a, b) {
                return compareRows(a, b, state.sortColIndex, sortType, state.sortDir);
            });
            rows.forEach(function (tr) {
                tbody.appendChild(tr);
            });
            // Keep empty placeholder rows at the bottom
            getEmptyRows().forEach(function (tr) {
                tbody.appendChild(tr);
            });
        }

        function renderPagination(totalFiltered, totalPages) {
            pagContainer.innerHTML = '';

            if (totalFiltered === 0) {
                pagContainer.classList.add('d-none');
                return;
            }
            pagContainer.classList.remove('d-none');

            const startIdx = (state.currentPage - 1) * state.pageSize + 1;
            const endIdx = Math.min(state.currentPage * state.pageSize, totalFiltered);

            const infoEl = document.createElement('div');
            infoEl.className = 'text-muted';
            infoEl.textContent = `Hiển thị ${startIdx}-${endIdx} / ${totalFiltered} dòng`;
            pagContainer.appendChild(infoEl);

            if (totalPages <= 1) {
                return;
            }

            const nav = document.createElement('nav');
            const ul = document.createElement('ul');
            ul.className = 'pagination pagination-sm mb-0';

            function addItem(label, targetPage, disabled, active) {
                const li = document.createElement('li');
                li.className = 'page-item' + (disabled ? ' disabled' : '') + (active ? ' active' : '');
                const a = document.createElement('button');
                a.type = 'button';
                a.className = 'page-link';
                a.textContent = label;
                if (!disabled && !active && targetPage !== null) {
                    a.addEventListener('click', function () {
                        state.currentPage = targetPage;
                        render();
                    });
                }
                li.appendChild(a);
                ul.appendChild(li);
            }

            addItem('Trước', state.currentPage - 1, state.currentPage === 1, false);
            getPaginationPages(state.currentPage, totalPages).forEach(function (p) {
                if (p === '...') {
                    addItem('...', null, true, false);
                } else {
                    addItem(String(p), p, false, p === state.currentPage);
                }
            });
            addItem('Sau', state.currentPage + 1, state.currentPage === totalPages, false);

            nav.appendChild(ul);
            pagContainer.appendChild(nav);
        }

        function render() {
            const allRows = getDataRows();
            const filter = typeof state.filterFn === 'function' ? state.filterFn : null;

            const matchedRows = [];
            allRows.forEach(function (tr) {
                const match = filter ? Boolean(filter(tr)) : true;
                if (match) {
                    matchedRows.push(tr);
                } else {
                    tr.style.display = 'none';
                }
            });

            const totalFiltered = matchedRows.length;
            const totalPages = Math.max(1, Math.ceil(totalFiltered / state.pageSize));
            if (state.currentPage > totalPages) state.currentPage = totalPages;
            if (state.currentPage < 1) state.currentPage = 1;

            const start = (state.currentPage - 1) * state.pageSize;
            const end = start + state.pageSize;

            matchedRows.forEach(function (tr, idx) {
                tr.style.display = (idx >= start && idx < end) ? '' : 'none';
            });

            getEmptyRows().forEach(function (tr) {
                tr.style.display = totalFiltered === 0 ? '' : 'none';
            });

            updateHeaderIcons();
            renderPagination(totalFiltered, totalPages);
        }

        // Bind sortable headers once
        const sortableHeaders = table.querySelectorAll('thead th.sortable-col');
        sortableHeaders.forEach(function (th) {
            ensureSortIcon(th);
            if (th.dataset.cemsBound === '1') return;
            th.dataset.cemsBound = '1';

            th.addEventListener('click', function () {
                const clickedCol = th.cellIndex;
                if (state.sortColIndex === clickedCol) {
                    state.sortDir = state.sortDir === 'asc' ? 'desc' : 'asc';
                } else {
                    state.sortColIndex = clickedCol;
                    state.sortDir = th.getAttribute('data-default-dir') === 'desc' ? 'desc' : 'asc';
                }
                state.currentPage = 1;
                applySortIfNeeded();
                render();
            });
        });

        applySortIfNeeded();
        render();

        const controller = {
            refresh: function () {
                applySortIfNeeded();
                render();
            },
            resetPage: function () {
                state.currentPage = 1;
                render();
            },
            setFilter: function (fn) {
                state.filterFn = fn;
                state.currentPage = 1;
                render();
            },
            getVisibleCount: function () {
                const allRows = getDataRows();
                const filter = typeof state.filterFn === 'function' ? state.filterFn : null;
                return filter ? allRows.filter(function (tr) { return Boolean(filter(tr)); }).length : allRows.length;
            }
        };

        table._cemsController = controller;
        return controller;
    }

    window.CemsTable = {
        init: initTable,
        create: initTable
    };
})(window);
