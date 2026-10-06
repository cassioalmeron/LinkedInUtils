import axios from 'axios';

const API_ORIGIN = String(import.meta.env.VITE_API_URL ?? '').replace(/\/+$/, '');

const api = axios.create({
  baseURL: `${API_ORIGIN}/api`,
});

export default api;
