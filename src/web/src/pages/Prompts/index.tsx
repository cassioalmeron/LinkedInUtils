import { useEffect, useState } from 'react'
import type { FormEvent } from 'react'
import { isAxiosError } from 'axios'
import { toast } from 'react-toastify'
import { getPrompts, updatePrompt } from '../../services/PromptsService'
import type { Prompt } from '../../services/PromptsService'
import './styles.css'

const getErrorMessage = (error: unknown): string => {
  if (isAxiosError<{ detail?: string }>(error) && error.response?.data?.detail) {
    return error.response.data.detail
  }
  return 'Failed to save the prompt.'
}

export function Prompts() {
  const [prompts, setPrompts] = useState<Prompt[]>([])
  const [selectedId, setSelectedId] = useState<number | null>(null)
  const [content, setContent] = useState<string>('')
  const [isLoading, setIsLoading] = useState<boolean>(true)
  const [isSaving, setIsSaving] = useState<boolean>(false)
  const [loadError, setLoadError] = useState<string>('')

  useEffect(() => {
    let isCurrent = true

    const loadPrompts = async () => {
      try {
        const data = await getPrompts()
        if (isCurrent) setPrompts(data)
      } catch {
        if (isCurrent) setLoadError('Failed to load the prompts.')
      } finally {
        if (isCurrent) setIsLoading(false)
      }
    }

    loadPrompts()
    return () => {
      isCurrent = false
    }
  }, [])

  const selectedPrompt = prompts.find(prompt => prompt.id === selectedId) ?? null
  const isUnchanged = selectedPrompt !== null && content === selectedPrompt.content

  const handleSelect = (prompt: Prompt) => {
    setSelectedId(prompt.id)
    setContent(prompt.content)
  }

  const handleSubmit = async (event: FormEvent<HTMLFormElement>) => {
    event.preventDefault()
    if (!selectedPrompt) return

    setIsSaving(true)
    try {
      const saved = await updatePrompt(selectedPrompt.id, { name: selectedPrompt.name, content })
      setPrompts(current => current.map(prompt => (prompt.id === saved.id ? saved : prompt)))
      setContent(saved.content)
      toast.success('Prompt saved.')
    } catch (error) {
      toast.error(getErrorMessage(error))
    } finally {
      setIsSaving(false)
    }
  }

  if (isLoading) return <p className="prompts-status" role="status">Loading prompts...</p>
  if (loadError) return <p className="prompts-status prompts-error" role="alert">{loadError}</p>
  if (prompts.length === 0) return <p className="prompts-status">No prompts found.</p>

  return (
    <div className="prompts-page">
      <aside className="prompts-list" aria-label="Prompts">
        <ul>
          {prompts.map(prompt => (
            <li key={prompt.id}>
              <button
                type="button"
                className={prompt.id === selectedId ? 'prompts-item prompts-item-selected' : 'prompts-item'}
                aria-pressed={prompt.id === selectedId}
                onClick={() => handleSelect(prompt)}
              >
                <span className="prompts-item-name">{prompt.name}</span>
                <span className="prompts-item-code">{prompt.code}</span>
              </button>
            </li>
          ))}
        </ul>
      </aside>

      <section className="prompts-editor">
        <p className="prompts-hint">
          Placeholders replaced when a comment is generated: <code>{'{text}'}</code> (the post),{' '}
          <code>{'{tone}'}</code> and <code>{'{observations}'}</code>. The <code>{'{text}'}</code>{' '}
          placeholder is required in the user prompt (<code>comment-user</code>).
        </p>

        {selectedPrompt ? (
          <form onSubmit={handleSubmit}>
            <label htmlFor="prompt-name">Name</label>
            <input id="prompt-name" type="text" value={selectedPrompt.name} readOnly />

            <label htmlFor="prompt-content">Content</label>
            <textarea
              id="prompt-content"
              value={content}
              onChange={event => setContent(event.target.value)}
              rows={22}
            />

            <button type="submit" className="prompts-save" disabled={isSaving || isUnchanged}>
              {isSaving ? 'Saving...' : 'Save'}
            </button>
          </form>
        ) : (
          <p className="prompts-status">Select a prompt to edit.</p>
        )}
      </section>
    </div>
  )
}
