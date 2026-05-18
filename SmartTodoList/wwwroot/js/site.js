// Smart Todo - Site JavaScript
// Micro-interactions and utility functions

document.addEventListener('DOMContentLoaded', function () {

    // Add staggered animation delay to todo cards
    document.querySelectorAll('.todo-card').forEach((card, index) => {
        card.style.animationDelay = `${index * 0.06}s`;
    });

    // Smooth hover effect for todo cards
    document.querySelectorAll('.todo-card').forEach(card => {
        card.addEventListener('mouseenter', function () {
            this.style.transition = 'all 0.25s cubic-bezier(0.4, 0, 0.2, 1)';
        });
    });

    // Add ripple effect to FAB
    const fab = document.querySelector('.fab');
    if (fab) {
        fab.addEventListener('mousedown', function (e) {
            this.style.transform = 'scale(1.05) rotate(90deg)';
        });
        fab.addEventListener('mouseup', function () {
            this.style.transform = '';
        });
    }

    // Auto-resize textareas
    document.querySelectorAll('textarea').forEach(textarea => {
        textarea.addEventListener('input', function () {
            this.style.height = 'auto';
            this.style.height = this.scrollHeight + 'px';
        });
    });

    // Update progress bar with animation on load
    const progressBar = document.querySelector('.progress-bar-fill');
    if (progressBar) {
        const width = progressBar.style.width;
        progressBar.style.width = '0%';
        setTimeout(() => {
            progressBar.style.width = width;
        }, 300);
    }

    // Set correct select value for sort dropdown
    const sortSelect = document.getElementById('sort-select');
    if (sortSelect) {
        const urlParams = new URLSearchParams(window.location.search);
        const sortBy = urlParams.get('sortBy') || 'DueDate';
        sortSelect.value = sortBy;
    }
});
