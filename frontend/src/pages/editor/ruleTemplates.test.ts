import { describe, expect, it } from 'vitest'
import { RULE_TEMPLATES, emptyRule } from './ruleTemplates'
import { translationOutdated } from './RuleEditor'

const CODES = [
  'present_simple',
  'present_continuous',
  'past_simple',
  'past_continuous',
  'present_perfect',
  'past_perfect',
  'future_will',
  'going_to',
  'modal_verbs',
  'passive',
  'conditionals',
  'comparison',
  'relative_clauses',
  'imperative',
  'questions',
  'there_is',
]

describe('rule templates', () => {
  it('has a filled template for every grammar tag', () => {
    expect(Object.keys(RULE_TEMPLATES).sort()).toEqual([...CODES].sort())
    for (const template of Object.values(RULE_TEMPLATES)) {
      expect(template.title.length).toBeLessThanOrEqual(80)
      expect(template.text.length).toBeGreaterThan(20)
      expect(template.example.length).toBeLessThanOrEqual(300)
      expect(template.titleUk.length).toBeLessThanOrEqual(80)
      expect(template.textUk.length).toBeGreaterThan(20)
      expect(template.text).not.toMatch(/[а-яіїєґ]/i)
      expect(template.textUk).toMatch(/[а-яіїєґ]/i)
    }
  })

  it('fills a new rule from the template or leaves it empty', () => {
    expect(emptyRule('past_simple').ruleTitle).toBe(RULE_TEMPLATES.past_simple.title)
    expect(emptyRule('past_simple').ruleTextUk).toBe(RULE_TEMPLATES.past_simple.textUk)
    expect(emptyRule(null)).toEqual({ ruleCode: null, ruleTitle: '', text: '', ruleExample: '', ruleTitleUk: '', ruleTextUk: '' })
  })

  it('warns when English text changed but translation is still the template', () => {
    const rule = { id: null, speaker: null, kind: 'Rule' as const, ...emptyRule('past_simple') }
    expect(translationOutdated(rule)).toBe(false)
    expect(translationOutdated({ ...rule, text: 'My own explanation.' })).toBe(true)
    expect(translationOutdated({ ...rule, text: 'My own explanation.', ruleTextUk: 'Моє пояснення.' })).toBe(false)
  })
})
