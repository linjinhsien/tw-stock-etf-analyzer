// F5 and Ctrl+Enter run the query (REQ-QRY-3). F5 would otherwise reload the WebView; Tab inserts spaces.
export function bindRunShortcut(element, dotnet) {
    element.addEventListener('keydown', (e) => {
        if (e.key === 'F5' || (e.ctrlKey && e.key === 'Enter')) {
            e.preventDefault();
            dotnet.invokeMethodAsync('RunFromShortcut');
        } else if (e.key === 'Tab' && !e.shiftKey) {
            e.preventDefault();
            const start = element.selectionStart;
            element.setRangeText('    ', start, element.selectionEnd, 'end');
            element.dispatchEvent(new Event('input', { bubbles: true }));
        }
    });
}
