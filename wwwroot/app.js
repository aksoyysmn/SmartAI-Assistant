/* ============================================================
   NAVIGATION
============================================================ */
function goTo(id, el) {
    document.querySelectorAll('.page').forEach(p => p.classList.remove('active'));
    document.querySelectorAll('.nav-item').forEach(n => n.classList.remove('active'));
    document.getElementById(id).classList.add('active');
    el.classList.add('active');

    if (id === 'dashboard') loadDashboard();
    if (id === 'documents') loadDocuments();
}

function goToChat(question) {
    goTo('chat', document.querySelectorAll('.nav-item')[1]);
    document.getElementById('chatInput').value = question;
}

/* ============================================================
   SVG HELPERS
============================================================ */
const SVG_DOC = `
  <svg viewBox="0 0 16 16" fill="none" stroke="#2563eb" stroke-width="1.5">
    <path d="M4 1h6l3 3v10a1 1 0 01-1 1H4a1 1 0 01-1-1V2a1 1 0 011-1z"/>
    <path d="M10 1v3h3"/>
  </svg>`;

const SVG_DOWN = `
  <svg viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="1.5">
    <path d="M8 3v7M5 7l3 3 3-3M2 13h12"/>
  </svg>`;

const SVG_DEL = `
  <svg viewBox="0 0 16 16" fill="none" stroke="currentColor" stroke-width="1.5">
    <path d="M3 4h10M6 4V2h4v2M5 4v8a1 1 0 001 1h4a1 1 0 001-1V4"/>
  </svg>`;

const SVG_MORE = `
  <svg viewBox="0 0 16 16" fill="currentColor">
    <circle cx="4" cy="8" r="1.2"/>
    <circle cx="8" cy="8" r="1.2"/>
    <circle cx="12" cy="8" r="1.2"/>
  </svg>`;

const SVG_AI_AVATAR = `
  <svg width="14" height="14" viewBox="0 0 16 16" fill="none" stroke="#fff" stroke-width="1.5">
    <circle cx="8" cy="5.5" r="2.5"/>
    <path d="M2 13c0-2.8 2.7-4.5 6-4.5s6 1.7 6 4.5"/>
  </svg>`;

/* ============================================================
   TOAST
============================================================ */
let toastTimer = null;

function showToast(msg, isError = false) {
    const t = document.getElementById('toast');
    t.textContent = msg;
    t.className = 'toast show' + (isError ? ' error' : '');
    clearTimeout(toastTimer);
    toastTimer = setTimeout(() => { t.className = 'toast'; }, 2800);
}

/* ============================================================
   SKELETON / EMPTY HELPERS
============================================================ */
function skeletonRows(count = 3) {
    return Array.from({ length: count }, () => `
    <div class="skeleton-row">
      <div class="sk-icon skeleton"></div>
      <div class="sk-info">
        <div class="sk-line skeleton" style="width:60%"></div>
        <div class="sk-line skeleton" style="width:35%"></div>
      </div>
      <div class="sk-badge skeleton"></div>
    </div>`).join('');
}

function emptyState(label) {
    return `
    <div class="empty-state">
      <svg viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.3">
        <path d="M9 13h6m-3-3v6M5 5h14a2 2 0 012 2v10a2 2 0 01-2 2H5a2 2 0 01-2-2V7a2 2 0 012-2z"/>
      </svg>
      ${label}
    </div>`;
}

/* ============================================================
   DASHBOARD
============================================================ */
async function loadDashboard() {
    renderStatsSkeleton();
    renderRecentDocsSkeleton();
    renderRecentQuestionsSkeleton();

    try {
        const res = await fetch(ENDPOINTS.stats);
        if (!res.ok) throw new Error(res.statusText);
        const data = await res.json();

        renderStats(data);
        renderRecentDocs(data.recentDocuments || []);
        renderRecentQuestions(data.recentQuestions || []);

        document.getElementById('sidebarDocCount').textContent = data.totalDocuments ?? '—';

    } catch (err) {
        console.error('[Dashboard]', err);
        showToast('Dashboard verisi yüklenemedi.', true);
        renderStatsError();
        document.getElementById('recentDocsBody').innerHTML = emptyState('Veri yüklenemedi.');
        document.getElementById('recentQBody').innerHTML = emptyState('Veri yüklenemedi.');
    }
}

function renderStatsSkeleton() {
    ['statDocs', 'statQuestions', 'statIndexed', 'statAvgTime'].forEach(id => {
        const el = document.getElementById(id);
        if (el) el.innerHTML = '<div class="sk-line skeleton" style="width:50%;height:26px;margin-bottom:4px"></div>';
    });
}

function renderStatsError() {
    ['statDocs', 'statQuestions', 'statIndexed', 'statAvgTime'].forEach(id => {
        const el = document.getElementById(id);
        if (el) el.textContent = '—';
    });
}

function renderStats(data) {
    const set = (id, val) => {
        const el = document.getElementById(id);
        if (el) el.textContent = val ?? '—';
    };
    set('statDocs', data.totalDocuments);
    set('statQuestions', data.totalQuestions);
    set('statIndexed', data.indexedDocuments);
    set('statAvgTime', data.avgResponseTime);
}

function renderRecentDocsSkeleton() {
    document.getElementById('recentDocsBody').innerHTML = skeletonRows(4);
}

function renderRecentQuestionsSkeleton() {
    document.getElementById('recentQBody').innerHTML = skeletonRows(4);
}

function renderRecentDocs(docs) {
    const container = document.getElementById('recentDocsBody');
    if (!docs.length) {
        container.innerHTML = emptyState('Henüz doküman yüklenmemiş.');
        return;
    }
    container.innerHTML = docs.map(doc => `
    <div class="dash-doc-row">
      <div class="file-icon">${SVG_DOC}</div>
      <div class="dash-doc-info">
        <div class="dash-doc-name">${escHtml(doc.name)}</div>
        <div class="dash-doc-meta">${doc.sizeMb ? doc.sizeMb + ' MB · ' : ''}${formatDate(doc.uploadedAt)}</div>
      </div>
      <span class="badge ${statusClass(doc.status)}">${statusLabel(doc.status)}</span>
    </div>`).join('');
}

function renderRecentQuestions(questions) {
    const container = document.getElementById('recentQBody');
    if (!questions.length) {
        container.innerHTML = emptyState('Henüz soru sorulmamış.');
        return;
    }
    container.innerHTML = questions.map(q => `
    <div class="q-item" onclick="goToChat('${escAttr(q.text)}')">
      <div class="q-text">${escHtml(q.text)}</div>
      <div class="q-time">${formatDate(q.askedAt)}</div>
    </div>`).join('');
}

/* ============================================================
   CHAT
============================================================ */
let isSending = false;
let conversationId = null;

async function sendMessage() {
    if (isSending) return;
    const input = document.getElementById('chatInput');
    const text = input.value.trim();
    if (!text) return;

    isSending = true;
    input.disabled = true;
    document.getElementById('sendBtn').disabled = true;

    appendMessage(text, 'user');
    input.value = '';
    showTyping();

    try {
        const res = await fetch(ENDPOINTS.chat, {
            method: 'POST',
            headers: { 'Content-Type': 'application/json' },
            body: JSON.stringify({ question: text, conversationId })
        });

        if (!res.ok) throw new Error(res.statusText);
        const data = await res.json();

        if (data.conversationId) conversationId = data.conversationId;

        removeTyping();
        appendMessage(data.answer, 'ai', data.sources);

    } catch (err) {
        console.error('[Chat]', err);
        removeTyping();
        appendMessage('Bir hata oluştu, lütfen tekrar deneyin.', 'ai');
    } finally {
        isSending = false;
        input.disabled = false;
        document.getElementById('sendBtn').disabled = false;
        input.focus();
    }
}

function appendMessage(text, role, sources = []) {
    const body = document.getElementById('chatBody');
    const div = document.createElement('div');
    div.className = `msg ${role}`;

    const avatar = role === 'ai'
        ? `<div class="msg-avatar">${SVG_AI_AVATAR}</div>`
        : `<div class="msg-avatar" style="font-size:11px;color:#6b7280;">
         <svg width="14" height="14" viewBox="0 0 16 16" fill="none" stroke="#6b7280" stroke-width="1.5">
           <circle cx="8" cy="5.5" r="2.5"/>
           <path d="M2 13c0-2.8 2.7-4.5 6-4.5s6 1.7 6 4.5"/>
         </svg>
       </div>`;

    let sourcesHtml = '';
    if (sources && sources.length) {
        sourcesHtml = `<div style="margin-top:7px;display:flex;flex-wrap:wrap;gap:5px;">
      ${sources.map(s => `
        <span style="font-size:11px;background:#f3f4f6;border:1px solid #e8eaed;color:#6b7280;padding:2px 7px;border-radius:4px;">
          📎 ${escHtml(s.documentName)}${s.page ? ' s.' + s.page : ''}
        </span>`).join('')}
    </div>`;
    }

    div.innerHTML = avatar + `<div><div class="bubble">${escHtml(text)}</div>${sourcesHtml}</div>`;
    body.appendChild(div);
    body.scrollTop = body.scrollHeight;
}

function showTyping() {
    const body = document.getElementById('chatBody');
    const div = document.createElement('div');
    div.className = 'msg ai';
    div.id = 'typingIndicator';
    div.innerHTML = `<div class="msg-avatar">${SVG_AI_AVATAR}</div>
    <div class="bubble"><div class="typing"><span></span><span></span><span></span></div></div>`;
    body.appendChild(div);
    body.scrollTop = body.scrollHeight;
}

function removeTyping() {
    const el = document.getElementById('typingIndicator');
    if (el) el.remove();
}

/* ============================================================
   DOCUMENTS
============================================================ */
async function loadDocuments() {
    const tbody = document.getElementById('docsTableBody');

    tbody.innerHTML = `
    ${[1, 2, 3, 4].map(() => `
      <div class="t-row" style="pointer-events:none">
        <div style="display:flex;align-items:center;gap:9px">
          <div class="sk-icon skeleton"></div>
          <div class="sk-line skeleton" style="width:160px;height:11px"></div>
        </div>
        <div class="sk-badge skeleton" style="width:80px;height:20px"></div>
        <div class="sk-line skeleton" style="height:11px"></div>
        <div class="sk-line skeleton" style="height:11px"></div>
        <div class="sk-line skeleton" style="height:11px"></div>
        <div class="sk-line skeleton" style="height:11px"></div>
        <div></div>
      </div>`).join('')}`;

    try {
        const res = await fetch(ENDPOINTS.documents);
        if (!res.ok) throw new Error(res.statusText);
        const docs = await res.json();

        renderDocsTable(docs);
        document.getElementById('sidebarDocCount').textContent = docs.length;

    } catch (err) {
        console.error('[Documents]', err);
        showToast('Dokümanlar yüklenemedi.', true);
        tbody.innerHTML = `<div style="grid-column:1/-1">${emptyState('Dokümanlar yüklenemedi.')}</div>`;
    }
}

function renderDocsTable(docs) {
    const tbody = document.getElementById('docsTableBody');
    if (!docs.length) {
        tbody.innerHTML = `<div style="grid-column:1/-1">${emptyState('Henüz doküman yüklenmemiş.')}</div>`;
        return;
    }

    tbody.innerHTML = docs.map(doc => `
    <div class="t-row" id="doc-row-${escAttr(doc.id)}">
      <div class="t-doc-name">
        <div class="file-icon">${SVG_DOC}</div>
        <span>${escHtml(doc.name)}</span>
      </div>
      <div><span class="badge ${statusClass(doc.status)}">${statusLabel(doc.status)}</span></div>
      <div class="t-muted">${doc.sizeMb != null ? doc.sizeMb + ' MB' : '—'}</div>
      <div class="t-muted">${doc.pageCount ?? '—'}</div>
      <div class="t-muted">${doc.chunkCount ?? '—'}</div>
      <div class="t-muted">${formatDate(doc.uploadedAt)}</div>
      <div class="row-actions">
        <button class="icon-btn" title="İndir" onclick="downloadDoc('${escAttr(doc.id)}', '${escAttr(doc.name)}')">${SVG_DOWN}</button>
        <button class="icon-btn del" title="Sil" onclick="deleteDoc('${escAttr(doc.id)}')">${SVG_DEL}</button>
        <button class="icon-btn" title="Daha fazla">${SVG_MORE}</button>
      </div>
    </div>`).join('');
}

async function downloadDoc(id, name) {
    try {
        const res = await fetch(ENDPOINTS.download(id));
        if (!res.ok) throw new Error(res.statusText);
        const blob = await res.blob();
        const url = URL.createObjectURL(blob);
        const a = document.createElement('a');
        a.href = url;
        a.download = name;
        a.click();
        URL.revokeObjectURL(url);
    } catch (err) {
        console.error('[Download]', err);
        showToast('İndirme başarısız.', true);
    }
}

async function deleteDoc(id) {
    if (!confirm('Bu dokümanı silmek istediğinize emin misiniz?')) return;

    const row = document.getElementById(`doc-row-${id}`);
    if (row) { row.style.opacity = '0.4'; row.style.pointerEvents = 'none'; }

    try {
        const res = await fetch(ENDPOINTS.document(id), { method: 'DELETE' });
        if (!res.ok) throw new Error(res.statusText);

        if (row) {
            row.style.transition = 'opacity 0.15s';
            row.style.opacity = '0';
            setTimeout(() => row.remove(), 150);
        }

        showToast('Doküman silindi.');

        const count = document.querySelectorAll('[id^="doc-row-"]').length - 1;
        document.getElementById('sidebarDocCount').textContent = count;

    } catch (err) {
        console.error('[Delete]', err);
        if (row) { row.style.opacity = '1'; row.style.pointerEvents = ''; }
        showToast('Silme işlemi başarısız.', true);
    }
}

/* ============================================================
   UPLOAD
============================================================ */
function onDrop(e) {
    e.preventDefault();
    document.getElementById('dropZone').classList.remove('drag');
    handleFiles(e.dataTransfer.files);
}

function handleFiles(files) {
    if (!files || !files.length) return;

    const wrap = document.getElementById('queueWrap');
    const list = document.getElementById('queueList');
    wrap.style.display = 'flex';

    Array.from(files).forEach(file => uploadFile(file, list));
}

async function uploadFile(file, list) {
    const pid = 'uf-' + Date.now() + '-' + Math.random().toString(36).slice(2);
    const size = (file.size / 1024 / 1024).toFixed(1);

    const item = document.createElement('div');
    item.className = 'q-file';
    item.id = pid;
    item.innerHTML = `
    <div class="q-ficon">${SVG_DOC}</div>
    <div class="q-fi">
      <div class="q-fname">${escHtml(file.name)}</div>
      <div class="q-fsize">${size} MB</div>
      <div class="progress-bar"><div class="progress-fill" id="${pid}-bar" style="width:0%"></div></div>
    </div>
    <span class="badge processing" id="${pid}-badge">Yükleniyor</span>`;
    list.appendChild(item);

    try {
        await uploadWithProgress(file, pid);

        document.getElementById(`${pid}-badge`).textContent = 'Tamamlandı';
        document.getElementById(`${pid}-badge`).className = 'badge ok';
        showToast(`${file.name} yüklendi.`);

        const countEl = document.getElementById('sidebarDocCount');
        const current = parseInt(countEl.textContent) || 0;
        countEl.textContent = current + 1;

    } catch (err) {
        console.error('[Upload]', err);
        document.getElementById(`${pid}-badge`).textContent = 'Başarısız';
        document.getElementById(`${pid}-badge`).className = 'badge fail';
        document.getElementById(`${pid}-bar`).style.background = '#ef4444';

        const fi = item.querySelector('.q-fi');
        const errDiv = document.createElement('div');
        errDiv.className = 'q-err';
        errDiv.textContent = err.message || 'Yükleme başarısız.';
        fi.appendChild(errDiv);
    }
}

function uploadWithProgress(file, pid) {
    return new Promise((resolve, reject) => {
        const xhr = new XMLHttpRequest();
        const form = new FormData();
        form.append('file', file);

        xhr.upload.addEventListener('progress', e => {
            if (e.lengthComputable) {
                const pct = Math.round((e.loaded / e.total) * 100);
                const bar = document.getElementById(`${pid}-bar`);
                if (bar) bar.style.width = pct + '%';
            }
        });

        xhr.addEventListener('load', () => {
            if (xhr.status >= 200 && xhr.status < 300) {
                const bar = document.getElementById(`${pid}-bar`);
                if (bar) bar.style.width = '100%';
                resolve(JSON.parse(xhr.responseText));
            } else {
                reject(new Error(`Sunucu hatası: ${xhr.status}`));
            }
        });

        xhr.addEventListener('error', () => reject(new Error('Ağ hatası.')));
        xhr.addEventListener('abort', () => reject(new Error('Yükleme iptal edildi.')));

        xhr.open('POST', ENDPOINTS.upload);
        xhr.send(form);
    });
}

/* ============================================================
   UTILITY
============================================================ */
function statusClass(status) {
    if (status === 'completed') return 'ok';
    if (status === 'processing') return 'processing';
    return 'fail';
}

function statusLabel(status) {
    if (status === 'completed') return 'Tamamlandı';
    if (status === 'processing') return 'İşleniyor';
    return 'Başarısız';
}

function formatDate(iso) {
    if (!iso) return '—';
    try {
        return new Date(iso).toLocaleDateString('tr-TR', {
            day: '2-digit', month: '2-digit', year: 'numeric'
        });
    } catch {
        return iso;
    }
}

function escHtml(str) {
    if (str == null) return '';
    return String(str)
        .replace(/&/g, '&amp;')
        .replace(/</g, '&lt;')
        .replace(/>/g, '&gt;')
        .replace(/"/g, '&quot;');
}

function escAttr(str) {
    if (str == null) return '';
    return String(str).replace(/'/g, "\\'");
}

/* ============================================================
   INIT
============================================================ */
document.addEventListener('DOMContentLoaded', () => {
    loadDashboard();
});