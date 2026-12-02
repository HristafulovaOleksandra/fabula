import type { LineForm } from '../../api/studio'
import { AutoGrowTextarea } from './AutoGrowTextarea'
import { useGrammarCatalog } from './grammar'
import { RULE_TEMPLATES, emptyRule } from './ruleTemplates'
import styles from './Editor.module.css'

interface RuleEditorProps {
  line: LineForm
  storyGrammar: string[]
  onChange: (line: LineForm) => void
}

const filled = (value: string | null | undefined) => !!value?.trim()

function isTemplateUntouched(line: LineForm) {
  const blank = ![line.ruleTitle, line.text, line.ruleExample, line.ruleTitleUk, line.ruleTextUk].some(filled)
  if (blank) return true
  const template = line.ruleCode ? RULE_TEMPLATES[line.ruleCode] : undefined
  return (
    !!template &&
    line.ruleTitle === template.title &&
    line.text === template.text &&
    line.ruleExample === template.example &&
    line.ruleTitleUk === template.titleUk &&
    line.ruleTextUk === template.textUk
  )
}

export function translationOutdated(line: LineForm) {
  const template = line.ruleCode ? RULE_TEMPLATES[line.ruleCode] : undefined
  if (!template) return false
  const englishChanged = line.ruleTitle !== template.title || line.text !== template.text
  const translationKept = line.ruleTitleUk === template.titleUk && line.ruleTextUk === template.textUk
  return englishChanged && translationKept
}

export function RuleEditor({ line, storyGrammar, onChange }: RuleEditorProps) {
  const catalog = useGrammarCatalog()
  const tags = catalog?.tags ?? []
  const own = tags.filter((tag) => storyGrammar.includes(tag.code as string))
  const other = tags.filter((tag) => !storyGrammar.includes(tag.code as string))

  const chooseGrammar = (code: string | null) => {
    if (isTemplateUntouched(line)) onChange({ ...line, ...emptyRule(code) })
    else onChange({ ...line, ruleCode: code })
  }

  const restoreTemplate = () => line.ruleCode && onChange({ ...line, ...emptyRule(line.ruleCode) })

  return (
    <div className={styles.ruleEditor}>
      <div className={styles.ruleHead}>
        <span className={styles.ruleBadge}>Правило</span>
        <select value={line.ruleCode ?? ''} onChange={(e) => chooseGrammar(e.target.value || null)} aria-label="Граматика правила">
          <option value="">Без конструкції</option>
          {own.length > 0 && (
            <optgroup label="Граматика історії">
              {own.map((tag) => (
                <option key={tag.id} value={tag.code as string}>
                  {tag.name}
                </option>
              ))}
            </optgroup>
          )}
          <optgroup label={own.length > 0 ? 'Інша граматика' : 'Граматика'}>
            {other.map((tag) => (
              <option key={tag.id} value={tag.code as string}>
                {tag.name}
              </option>
            ))}
          </optgroup>
        </select>
        {line.ruleCode && !isTemplateUntouched(line) && (
          <button type="button" className={styles.linkButton} onClick={restoreTemplate}>
            Повернути шаблон
          </button>
        )}
      </div>
      <input
        maxLength={80}
        placeholder="Rule title"
        value={line.ruleTitle ?? ''}
        onChange={(e) => onChange({ ...line, ruleTitle: e.target.value })}
        aria-label="Назва правила англійською"
      />
      <AutoGrowTextarea
        maxLength={1000}
        rows={2}
        placeholder="Explain the rule in simple English"
        value={line.text}
        onChange={(e) => onChange({ ...line, text: e.target.value })}
        aria-label="Пояснення англійською"
      />
      <input
        maxLength={300}
        placeholder="Example"
        value={line.ruleExample ?? ''}
        onChange={(e) => onChange({ ...line, ruleExample: e.target.value })}
        aria-label="Приклад"
      />
      <details className={styles.ruleTranslation} open={translationOutdated(line) || undefined}>
        <summary>
          Переклад для учня (українською){!filled(line.ruleTextUk) && ' – немає, учень бачитиме лише англійською'}
        </summary>
        <div className={styles.ruleTranslationBody}>
          {translationOutdated(line) && (
            <small className={styles.ruleWarn}>Англійський текст змінено, а переклад – ще з шаблону. Онови його.</small>
          )}
          <input
            maxLength={80}
            placeholder="Назва українською"
            value={line.ruleTitleUk ?? ''}
            onChange={(e) => onChange({ ...line, ruleTitleUk: e.target.value })}
            aria-label="Назва правила українською"
          />
          <AutoGrowTextarea
            maxLength={1000}
            rows={2}
            placeholder="Пояснення українською"
            value={line.ruleTextUk ?? ''}
            onChange={(e) => onChange({ ...line, ruleTextUk: e.target.value })}
            aria-label="Пояснення українською"
          />
        </div>
      </details>
    </div>
  )
}
