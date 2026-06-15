// ── API YAPILANDIRMASI ─────────────────────────────
const API_BASE_URL = 'http://localhost:5051/api';

const ENDPOINTS = {

    // Dashboard
    stats: `${API_BASE_URL}/dashboard/stats`,

    // Dokümanlar
    documents: `${API_BASE_URL}/documents`,
    document: (id) => `${API_BASE_URL}/documents/${id}`,
    download: (id) => `${API_BASE_URL}/documents/${id}/download`,

    // Upload
    upload: `${API_BASE_URL}/documents/upload`,

    // Chat
    chat: `${API_BASE_URL}/chat/ask`,
};