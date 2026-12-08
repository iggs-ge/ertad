// "Download picture" of the share page (M-15, TECHNICAL 13.2): the server's 1200 × 630 SVG card, drawn on a canvas in the browser and saved
// as a PNG, because Viber and Facebook take no SVG upload. No package and no outside service: the SVG comes from the same origin.

export const CARD_WIDTH = 1200
export const CARD_HEIGHT = 630

/** Loads the SVG at `cardPath` into an image. */
function loadImage(url: string): Promise<HTMLImageElement> {
  return new Promise((resolve, reject) => {
    const image = new Image(CARD_WIDTH, CARD_HEIGHT)
    image.addEventListener('load', () => resolve(image), { once: true })
    image.addEventListener('error', () => reject(new Error('The picture could not be made.')), { once: true })
    image.src = url
  })
}

/** The card as a PNG blob. */
export async function cardPng(cardPath: string): Promise<Blob> {
  const svg = await fetch(cardPath).then((answer) => {
    if (!answer.ok) throw new Error('The picture could not be made.')
    return answer.blob()
  })
  const url = URL.createObjectURL(new Blob([svg], { type: 'image/svg+xml' }))
  try {
    const image = await loadImage(url)
    const canvas = document.createElement('canvas')
    canvas.width = CARD_WIDTH
    canvas.height = CARD_HEIGHT
    const context = canvas.getContext('2d')
    if (!context) throw new Error('The picture could not be made.')
    context.drawImage(image, 0, 0, CARD_WIDTH, CARD_HEIGHT)
    return await new Promise<Blob>((resolve, reject) =>
      canvas.toBlob((blob) => (blob ? resolve(blob) : reject(new Error('The picture could not be made.'))), 'image/png'),
    )
  } finally {
    URL.revokeObjectURL(url)
  }
}

/** Saves the card as ertad-<code>.png. */
export async function downloadCard(cardPath: string, code: string) {
  const png = await cardPng(cardPath)
  const url = URL.createObjectURL(png)
  const link = document.createElement('a')
  link.href = url
  link.download = `ertad-${code}.png`
  link.click()
  setTimeout(() => URL.revokeObjectURL(url), 0)
}
