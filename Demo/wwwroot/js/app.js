// Dropdown: a click closes every open dropdown except the one clicked in
$(document).on('click', e => {
    const current = $(e.target).closest('details.dropdown')[0];
    $('details.dropdown[open]').not(current).prop('open', false);
});

// Initiate GET request (AJAX-supported)
$(document).on('click', '[data-get]', e => {
    e.preventDefault();
    const url = e.target.dataset.get;
    location = url || location;
});

// Initiate POST request (AJAX-supported)
$(document).on('click', '[data-post]', e => {
    e.preventDefault();
    // Optional: data-confirm shows a confirm box first
    const message = e.target.dataset.confirm;
    if (message && !confirm(message)) return;
    const url = e.target.dataset.post;
    const f = $('<form>').appendTo(document.body)[0];
    f.method = 'post';
    f.action = url || location;
    f.submit();
});

// Trim input
$('[data-trim]').on('change', e => {
    e.target.value = e.target.value.trim();
});

// Auto uppercase
$('[data-upper]').on('input', e => {
    const a = e.target.selectionStart;
    const b = e.target.selectionEnd;
    e.target.value = e.target.value.toUpperCase();
    e.target.setSelectionRange(a, b);
});

// RESET form
$('[type=reset]').on('click', e => {
    e.preventDefault();
    location = location;
});

// Check all checkboxes
$('[data-check]').on('click', e => {
    e.preventDefault();
    const name = e.target.dataset.check;
    $(`[name=${name}]`).prop('checked', true);
});

// Uncheck all checkboxes
$('[data-uncheck]').on('click', e => {
    e.preventDefault();
    const name = e.target.dataset.uncheck;
    $(`[name=${name}]`).prop('checked', false);
});

// Row checkable (AJAX-supported)
$(document).on('click', '[data-checkable]', e => {
    if ($(e.target).is(':input,a')) return;
    
    $(e.currentTarget)
        .find(':checkbox')
        .prop('checked', (i, v) => !v);
});

// Photo preview
$('.upload input').on('change', e => {
    const f = e.target.files[0];
    const img = $(e.target).siblings('img')[0];

    img.dataset.src ??= img.src;

    if (f && f.type.startsWith('image/')) {
        img.onload = e => URL.revokeObjectURL(img.src);
        img.src = URL.createObjectURL(f);
    }
    else {
        img.src = img.dataset.src;
        e.target.value = '';
    }

    // Trigger input validation
    $(e.target).valid();
});

// Password eye icon: an open eye shows the password, an eye with a line hides it
const eyeIcon    = '<svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true" focusable="false"><path d="M1 12s4-7 11-7 11 7 11 7-4 7-11 7S1 12 1 12z"/><circle cx="12" cy="12" r="3"/></svg>';
const eyeOffIcon = '<svg viewBox="0 0 24 24" width="20" height="20" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true" focusable="false"><path d="M1 12s4-7 11-7 11 7 11 7-4 7-11 7S1 12 1 12z"/><circle cx="12" cy="12" r="3"/><line x1="3" y1="3" x2="21" y2="21"/></svg>';

$('[data-show-password]').html(eyeIcon);

// Show or hide the password in the input next to the icon
$(document).on('click', '[data-show-password]', e => {
    const b = e.currentTarget;
    const input = $(b).siblings('input')[0];
    const show = input.type == 'password';
    input.type = show ? 'text' : 'password';
    $(b).html(show ? eyeOffIcon : eyeIcon);
    b.setAttribute('aria-label', show ? 'Hide password' : 'Show password');
});

// Password requirements checklist: the list names its input in data-password-rules
// (same character classes as the [RegularExpression] in ViewModels.cs)
const passwordRules = {
    length: v => v.length >= 8 && v.length <= 50,
    lower:  v => /[a-z]/.test(v),
    upper:  v => /[A-Z]/.test(v),
    number: v => /[0-9]/.test(v),
    symbol: v => /[^A-Za-z0-9]/.test(v),
};

$('[data-password-rules]').each((i, list) => {
    $('#' + list.dataset.passwordRules).on('input', e => {
        const v = e.target.value;
        $(list).find('[data-rule]').each((j, li) => {
            const met = passwordRules[li.dataset.rule](v);
            $(li).toggleClass('met', met);
            $(li).find('.mark').text(met ? '✓' : '✗');
        });
    });
});
