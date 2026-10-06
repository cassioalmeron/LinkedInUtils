import { HashRouter, NavLink, Route, Routes } from 'react-router-dom'
import { ToastContainer } from 'react-toastify'
import 'react-toastify/dist/ReactToastify.css'
import './App.css'
import { Home } from './pages/Home'
import { Prompts } from './pages/Prompts'

function App() {
  return (
    <HashRouter>
      <nav className="app-nav" aria-label="Main">
        <NavLink to="/" end>Comment</NavLink>
        <NavLink to="/prompts">Prompts</NavLink>
      </nav>
      <Routes>
        <Route path="/" element={<Home />} />
        <Route path="/prompts" element={<Prompts />} />
      </Routes>
      <ToastContainer
        position="top-right"
        autoClose={3000}
        hideProgressBar={false}
        newestOnTop={false}
        closeOnClick
        rtl={false}
        pauseOnFocusLoss
        draggable
        pauseOnHover
        theme="dark"
      />
    </HashRouter>
  )
}

export default App
