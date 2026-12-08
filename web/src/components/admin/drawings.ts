import type { Drawing } from '../../api/types'

/** G-17: the drawings a category or product can show; 'letter' is the neutral tile with the first letter. */
export const DRAWINGS: { value: Drawing; label: string }[] = [
  { value: 'grains', label: 'Grains' },
  { value: 'rootVeg', label: 'Root vegetables' },
  { value: 'fruit', label: 'Fruit' },
  { value: 'honey', label: 'Honey' },
  { value: 'dairy', label: 'Dairy' },
  { value: 'eggs', label: 'Eggs' },
  { value: 'cleaning', label: 'Cleaning' },
  { value: 'baby', label: 'Baby' },
  { value: 'pets', label: 'Pets' },
  { value: 'electronics', label: 'Electronics' },
  { value: 'fuel', label: 'Fuel' },
  { value: 'water', label: 'Water' },
  { value: 'feast', label: 'Feast' },
  { value: 'school', label: 'School' },
  { value: 'service', label: 'Service' },
  { value: 'letter', label: 'First letter' },
]
