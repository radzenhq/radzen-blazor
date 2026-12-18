var require = { paths: { 'vs': 'https://cdnjs.cloudflare.com/ajax/libs/monaco-editor/0.34.1/min/vs' } };
var instances = {};
var monacoLoader;
function loadMonaco() {
    monacoLoader = monacoLoader || new Promise(function (resolve, reject) {
        var script = document.createElement('script');
        script.src = 'https://cdnjs.cloudflare.com/ajax/libs/monaco-editor/0.34.1/min/vs/loader.min.js';
        script.onload = function () {
            window.require(['vs/editor/editor.main'], resolve, reject);
        };
        script.onerror = function () {
            monacoLoader = null;
            reject(new Error('Monaco loader failed to load'));
        };
        document.head.appendChild(script);
    });
    return monacoLoader;
}
async function createEditor(element, id, ref, options) {
    try {
        await loadMonaco();
    } catch (e) {
        return null;
    }
    var instance = monaco.editor.create(element, options);
    var subscription = instance.onDidChangeModelContent(function () {
        ref.invokeMethodAsync('OnChangeAsync', instance.getValue()).catch(function () {});
    });
    var originalDispose = instance.dispose.bind(instance);
    instance.dispose = function () {
        if (subscription) { subscription.dispose(); subscription = null; }
        delete instances[id];
        originalDispose();
    };
    instances[id] = instance;
    return instance;
}

var colorizedSources = new WeakMap();
document.addEventListener('click', function (e) {
    var button = e.target.closest && e.target.closest('.code-viewer-copy');
    if (button) {
        var code = button.closest('.code-viewer').querySelector('.example-source code');
        if (code) {
            navigator.clipboard.writeText(colorizedSources.get(code) || code.textContent);
        }
    }
});

document.addEventListener('copy', function (e) {
    var selection = document.getSelection();
    var node = selection && selection.anchorNode;
    var element = node && (node.nodeType === 1 ? node : node.parentElement);
    if (element && element.closest('.example-source')) {
        e.clipboardData.setData('text/plain', selection.toString().replace(/\u00a0/g, ' '));
        e.preventDefault();
    }
});

async function colorizeSource(element) {
    try {
        await loadMonaco();
    } catch (e) {
        return;
    }
    if (element.isConnected) {
        colorizedSources.set(element, element.textContent);
        await monaco.editor.colorizeElement(element, { theme: 'vs' });
    }
}

function scrollToBottom(id) {
    var el = document.getElementById(id);
    if (el) el.scrollTop = el.scrollHeight;
}

function scrollToElement(selector) {
    var el = document.querySelector(selector);
    if (el) el.scrollIntoView({ behavior: 'smooth' });
}

function showMapInfoWindow(mapId, markerTitle, message) {
    var mapData = Radzen[mapId];
    if (!mapData || !mapData.instance) return;
    var map = mapData.instance;
    if (!map.markers) return;
    var marker = map.markers.find(function(m) { return m.title == markerTitle; });
    if (window.infoWindow) window.infoWindow.close();
    window.infoWindow = new google.maps.InfoWindow({ content: message });
    setTimeout(function() { window.infoWindow.open(map, marker); }, 200);
}

window.addEventListener('message', function (e) {
    if (e.origin === 'https://blocks.radzen.com' && e.data && e.data.type === 'radzen-block-resize') {
        document.querySelectorAll('iframe').forEach(function (frame) {
            if (frame.contentWindow === e.source) {
                frame.style.height = e.data.height + 'px';
            }
        });
    }
});
