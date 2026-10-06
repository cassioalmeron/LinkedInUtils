import { useState } from 'react'
import { toast } from 'react-toastify'
import { getComments, getContentByUrl } from '../../services/CommentsService'
import Footer from '../../components/Footer/Index'
import './styles.css'

export function Home() {
  const [inputText, setInputText] = useState<string>('')
  const [generatedComment, setGeneratedComment] = useState<string>('')
  const [isLoading, setIsLoading] = useState<boolean>(false)
  const [isSearching, setIsSearching] = useState<boolean>(false)
  const [error, setError] = useState<string>('')

  const handleGenerateClick = async () => {
    const tone = (document.getElementById('tone') as HTMLSelectElement)?.value
    const observations = (document.getElementById('observations-text') as HTMLTextAreaElement)?.value

    if (!inputText.trim()) {
      toast.error('Please enter some text to generate a comment for.')
      return
    }

    setIsLoading(true)
    setError('')
    setGeneratedComment('')

    try {
      const comment = await getComments(inputText, tone, observations || '')
      setGeneratedComment(comment)
    } catch (err) {
      toast.error('Failed to generate comment.')
      setError('Failed to generate comment. Please check your API key and try again.')
      console.error('Error generating comment:', err)
    } finally {
      setIsLoading(false)
    }
  }

  const handleGenerateClickByUrl = async () => {
    const url = (document.getElementById('url') as HTMLInputElement)?.value
    
    if (!url.trim()) {
      toast.error('Please enter a URL to search.')
      return
    }

    setIsSearching(true)
    setError('')
    
    try {
      const content = await getContentByUrl(url)
      setInputText(content)
    } catch (err) {
      toast.error('Failed to fetch content from URL. Please check the URL and try again.')
      console.error('Error fetching content:', err)
    } finally {
      setIsSearching(false)
    }
  }

  const handleCopyClick = async () => {
    if (!generatedComment) return
    try {
      await navigator.clipboard.writeText(generatedComment)
      toast.success('Comment copied to clipboard!')
    } catch {
      toast.error('Failed to copy to clipboard')
    }
  }

  const handleUrlKeyPress = (e: React.KeyboardEvent<HTMLInputElement>) => {
    if (e.key === 'Enter') {
      handleGenerateClickByUrl()
    }
  }

  return (
    <>
      <div className="home-page">
        <p>Generate a comment for your LinkedIn post.</p>
        
        <div className="home-row">
          <label htmlFor="url" className="home-label">URL</label>
          <input 
            id="url"
            type="url"
            placeholder="Enter URL here..."
            onKeyPress={handleUrlKeyPress}
            className="home-url-input"
          />
          <button 
            disabled={isSearching}
            className="home-btn home-search-btn"
            onClick={handleGenerateClickByUrl}>
            {isSearching ? 'Searching...' : 'Search on LinkedIn'}
          </button>
        </div>
        <textarea
          id="input-text"
          value={inputText}
          onChange={(e) => setInputText(e.target.value)}
          placeholder="Type your text here..."
          rows={25}
          className="home-textarea"
        />
        <div className="home-row">
          <label htmlFor="tone" className="home-label">Ton</label>
          <select id="tone" name="tone" className="home-tone-select">
            <option>✅ Agreement</option>
            <option>📊 Analytical</option>
            <option>🛡️ Authoritative</option>
            <option>😊 Casual</option>
            <option>🚧 Cautious</option>
            <option>🤝 Conciliatory</option>
            <option>🧐 Critical</option>
            <option>🤔 Disagreement</option>
            <option>🤗 Empathetic</option>
            <option>🎉 Enthusiastic</option>
            <option>😊 Friendly</option>
            <option>😂 Humorous</option>
            <option>📚 Informative</option>
            <option>✨ Inspirational</option>
            <option>📖 Narrative</option>
            <option>⚖️ Neutral</option>
            <option>🌞 Optimistic</option>
            <option>🗣️ Persuasive</option>
            <option>🌧️ Pessimistic</option>
            <option>👔 Professional</option>
            <option>❓ Questioning</option>
            <option>💭 Reflective</option>
            <option>👍 Supportive</option>
            <option>🌟 Visionary</option>
          </select>
        </div>
        <textarea
          id="observations-text"
          placeholder="Observations..."
          rows={5}
          className="home-textarea"
        />
        <div className="home-action">
          <button 
            onClick={handleGenerateClick} 
            disabled={isLoading}
            className="home-btn home-generate-btn"
          >
            {isLoading ? 'Generating...' : 'Generate Comment'}
          </button>
        </div>

        {error && (
          <div className="home-error">
            {error}
          </div>
        )}

        {generatedComment && (
          <div className="home-result">
            <div className="home-result-text">
              {generatedComment}
            </div>
            <div>
              <button
                onClick={handleCopyClick}
                aria-label="Copy to clipboard"
                title="Copy to clipboard"
                className="home-copy-btn"
              >
                📋
              </button>
            </div>
          </div>
        )}

        <Footer />
      </div>
    </>
  )
}
