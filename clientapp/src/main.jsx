import React from 'react';
import { createRoot } from 'react-dom/client';
import { BrowserRouter } from 'react-router-dom';
import App from './App';
import { VinaI18nProvider } from './vinacore-ui';
import '@fontsource-variable/josefin-sans/wght.css';
import './vinacore-ui/styles/vinacore-responsive.css';
import './styles.css';

createRoot(document.getElementById('root')).render(
  <React.StrictMode>
    <VinaI18nProvider>
      <BrowserRouter>
        <App />
      </BrowserRouter>
    </VinaI18nProvider>
  </React.StrictMode>
);
