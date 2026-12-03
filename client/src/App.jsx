import { useState } from 'react'
import './App.css'

const radii = [1, 3, 5, 10]
const restaurantCategories = [
  ['fast_food_restaurant', 'Fast food'],
  ['fine_dining_restaurant', 'Fine dining'],
  ['buffet_restaurant', 'Buffet'],
  ['family_restaurant', 'Family dining'],
  ['seafood_restaurant', 'Seafood'],
  ['vegetarian_restaurant', 'Vegetarian'],
  ['pizza_restaurant', 'Pizza'],
  ['barbecue_restaurant', 'Barbecue'],
]
const serviceOptionChoices = [
  ['dine_in', 'Dine-in'],
  ['takeout', 'Takeout'],
  ['delivery', 'Delivery'],
]

function Icon({ name, size = 20 }) {
  const paths = {
    pin: <><path d="M20 10c0 5-8 11-8 11S4 15 4 10a8 8 0 1 1 16 0Z" /><circle cx="12" cy="10" r="2.5" /></>,
    arrow: <><path d="M5 12h14M13 6l6 6-6 6" /></>,
    sparkle: <><path d="m12 3 1.8 5.2L19 10l-5.2 1.8L12 17l-1.8-5.2L5 10l5.2-1.8L12 3ZM19 15l.8 2.2L22 18l-2.2.8L19 21l-.8-2.2L16 18l2.2-.8L19 15Z" /></>,
    refresh: <><path d="M20 7v5h-5M4 17v-5h5" /><path d="M5.5 9A7 7 0 0 1 17 6l3 6M4 12l3 6a7 7 0 0 0 11.5-3" /></>,
    compass: <><circle cx="12" cy="12" r="9" /><path d="m15.5 8.5-2 5-5 2 2-5 5-2Z" /></>,
  }
  return <svg width={size} height={size} viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="1.7" strokeLinecap="round" strokeLinejoin="round" aria-hidden="true">{paths[name]}</svg>
}

function getLocation() {
  return new Promise((resolve, reject) => {
    if (!navigator.geolocation) {
      reject(new Error('Your browser does not support location access.'))
      return
    }
    navigator.geolocation.getCurrentPosition(resolve, (error) => {
      const messages = {
        1: 'Location access was denied. Allow location access in your browser and try again.',
        2: 'Your location is unavailable. Check your device settings and try again.',
        3: 'Finding your location timed out. Please try again.',
      }
      reject(new Error(messages[error.code] || 'Unable to find your location. Please try again.'))
    }, { enableHighAccuracy: false, timeout: 15000, maximumAge: 60000 })
  })
}

function App() {
  const [radius, setRadius] = useState(3)
  const [categories, setCategories] = useState([])
  const [serviceOptions, setServiceOptions] = useState([])
  const [place, setPlace] = useState(null)
  const [count, setCount] = useState(0)
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState('')
  const [origin, setOrigin] = useState('current')
  const [query, setQuery] = useState('')
  const [locations, setLocations] = useState(null)
  const [selectedLocation, setSelectedLocation] = useState(null)
  const [searching, setSearching] = useState(false)
  const [locationError, setLocationError] = useState('')

  function changeOrigin(value) {
    setOrigin(value)
    setPlace(null)
    setError('')
    setLocationError('')
  }

  async function searchLocations() {
    if (!query.trim()) return
    setSearching(true)
    setLocationError('')
    setLocations(null)
    setSelectedLocation(null)
    setPlace(null)
    setError('')
    try {
      const response = await fetch('/api/locations', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ query: query.trim() }),
      })
      const data = await response.json()
      if (!response.ok) throw new Error(data.error || data.detail || 'Could not search for locations. Please try again.')
      setLocations(data.locations)
    } catch (err) {
      setLocationError(err.message || 'Could not search for locations. Please try again.')
    } finally {
      setSearching(false)
    }
  }

  async function findPlace() {
    setLoading(true)
    setError('')
    try {
      const coordinates = origin === 'current' ? (await getLocation()).coords : selectedLocation.location
      const response = await fetch('/api/suggestions', {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({
          latitude: coordinates.latitude,
          longitude: coordinates.longitude,
          radiusMeters: radius * 1000,
          excludePlaceId: place?.id,
          categories,
          serviceOptions,
        }),
      })
      const data = await response.json()
      if (!response.ok) throw new Error(data.error || data.detail || 'Something went wrong. Please try again.')
      setPlace(data.place)
      setCount(data.count)
    } catch (err) {
      setError(err.message || 'Something went wrong. Please try again.')
    } finally {
      setLoading(false)
    }
  }

  return (
    <div className="app">
      <header className="site-header">
        <a className="brand" href="/" aria-label="UpToYou home"><span className="brand-mark"><Icon name="sparkle" size={19} /></span> up<span>to</span>you<span className="brand-dot">.</span></a>
        <div className="header-note"><span className="header-dot" /> YOUR NEXT GOOD MEAL AWAITS</div>
        <a className="header-link" href="#how-it-works">How it works <span>↗</span></a>
      </header>

      <main>
        <section className="hero">
          <div className="eyebrow"><span /> FOR THE DELICIOUSLY INDECISIVE <span /></div>
          <h1>Good food.<br /><em>Zero</em> overthinking.</h1>
          <p>Skip the endless scrolling. We’ll find you a great<br className="desktop-break" /> place to eat, right around the corner.</p>
        </section>

        <section className="discovery-card" aria-label="Find a restaurant">
          <div className="photo-panel">
            <div className="photo-top"><span>THE WORLD IS YOUR MENU</span><Icon name="sparkle" size={21} /></div>
            <img className="photo-logo" src="/uptoyou-logo.png" alt="UpToYou's smiling map pin mascot holding a fork and spoon" />
            <div className="photo-bottom">
              <span className="photo-kicker">A LITTLE SPONTANEITY GOES A LONG WAY</span>
              <p>Let’s make<br /><em>some plans.</em></p>
              <div className="photo-line" />
            </div>
          </div>

          <div className="find-panel">
            <div className="panel-heading"><span className="mini-icon"><Icon name="compass" size={18} /></span><span>YOUR NEXT BITE</span><span className="panel-number">01 / 01</span></div>
            <h2>Let’s find your<br /><em>somewhere.</em></h2>
            <p className="panel-description">A new favorite, an old classic, or a hidden gem—open now according to Google, with a review from the last two years.</p>

            <div className="divider" />
            <fieldset className="origin-field">
              <legend>WHERE SHOULD WE LOOK?</legend>
              <div className="origin-options">
                <label className={origin === 'current' ? 'origin-option active' : 'origin-option'}>
                  <input type="radio" name="origin" value="current" checked={origin === 'current'} onChange={() => changeOrigin('current')} disabled={loading || searching} />
                  <Icon name="pin" size={17} /> Current location
                </label>
                <label className={origin === 'search' ? 'origin-option active' : 'origin-option'}>
                  <input type="radio" name="origin" value="search" checked={origin === 'search'} onChange={() => changeOrigin('search')} disabled={loading || searching} />
                  <Icon name="compass" size={17} /> Search a place
                </label>
              </div>
            </fieldset>
            {origin === 'search' && <div className="location-search">
              <label htmlFor="location-query">Search for a city, address, or place</label>
              <div className="search-controls">
                <input id="location-query" type="search" value={query} maxLength={200} placeholder="e.g. Makati, Philippines" disabled={loading || searching}
                  onChange={(event) => { setQuery(event.target.value); setSelectedLocation(null); setLocations(null); setPlace(null); setLocationError(''); setError('') }}
                  onKeyDown={(event) => { if (event.key === 'Enter') { event.preventDefault(); searchLocations() } }} />
                <button type="button" onClick={searchLocations} disabled={loading || searching || !query.trim()}>{searching ? 'Searching...' : 'Search'}</button>
              </div>
              {locationError && <p className="error" role="alert">{locationError}</p>}
              <div aria-live="polite">
                {locations?.length === 0 && <p className="location-hint">No locations found. Try a more specific search.</p>}
                {locations?.length > 0 && <div className="location-results">
                  <p className="location-hint">Select a starting point:</p>
                  {locations.map((location) => <div className="location-result" key={location.id}>
                    <button type="button" className={selectedLocation?.id === location.id ? 'location-choice selected' : 'location-choice'} disabled={loading || searching}
                      aria-pressed={selectedLocation?.id === location.id} onClick={() => { setSelectedLocation(location); setPlace(null); setError('') }}>
                      <strong>{location.displayName.text}</strong>
                      {location.formattedAddress && <span>{location.formattedAddress}</span>}
                    </button>
                    {location.attributions?.map((attribution, index) => attribution.provider && <div className="provider" key={`${attribution.provider}-${index}`}>{attribution.providerUri ? <a href={attribution.providerUri} target="_blank" rel="noreferrer">{attribution.provider}</a> : attribution.provider}</div>)}
                  </div>)}
                  <div className="attribution" translate="no">Google Maps</div>
                </div>}
              </div>
              {!selectedLocation && <p className="location-hint">Search and select a place to use as your starting point.</p>}
            </div>}
            <fieldset>
              <legend>HOW FAR ARE YOU WILLING TO GO?</legend>
              <div className="radius-options">
                {radii.map((value) => <button key={value} type="button" className={radius === value ? 'radius active' : 'radius'} aria-pressed={radius === value} onClick={() => setRadius(value)} disabled={loading}>{value} km</button>)}
              </div>
            </fieldset>
            <fieldset className="categories-field">
              <legend>WHAT ARE YOU IN THE MOOD FOR? <span>(OPTIONAL)</span></legend>
              <p className="category-hint">Choose any, or leave all unselected for every restaurant.</p>
              <div className="category-options">
                {restaurantCategories.map(([value, label]) => <label key={value} className={categories.includes(value) ? 'category-option active' : 'category-option'}>
                  <input type="checkbox" checked={categories.includes(value)} disabled={loading || searching}
                    onChange={(event) => {
                      const checked = event.target.checked
                      setCategories(current => checked ? [...current, value] : current.filter(category => category !== value))
                      setPlace(null)
                      setError('')
                    }} />
                  {label}
                </label>)}
              </div>
            </fieldset>
            <fieldset className="categories-field">
              <legend>HOW DO YOU WANT TO EAT? <span>(OPTIONAL)</span></legend>
              <p className="category-hint">Only show places offering every option you select.</p>
              <div className="category-options">
                {serviceOptionChoices.map(([value, label]) => <label key={value} className={serviceOptions.includes(value) ? 'category-option active' : 'category-option'}>
                  <input type="checkbox" checked={serviceOptions.includes(value)} disabled={loading || searching}
                    onChange={(event) => {
                      const checked = event.target.checked
                      setServiceOptions(current => checked ? [...current, value] : current.filter(option => option !== value))
                      setPlace(null)
                      setError('')
                    }} />
                  {label}
                </label>)}
              </div>
            </fieldset>
            <button type="button" className="find-button" onClick={findPlace} disabled={loading || searching || (origin === 'search' && !selectedLocation)}>
              <span><Icon name={place ? 'refresh' : 'sparkle'} size={19} /> {loading ? 'Finding your next bite...' : place ? 'Surprise me again' : 'Find me a place'}</span><Icon name="arrow" size={21} />
            </button>
            <p className="privacy-note"><Icon name="pin" size={13} /> Your chosen location is used to find nearby places.</p>
            {error && <p className="error" role="alert">{error}</p>}
          </div>
        </section>

        {place && <section className="result" aria-live="polite">
          <div className="result-heading"><div><div className="result-kicker"><Icon name="sparkle" size={16} /> THE PICK IS IN</div><h2>Looks like you’re going to...</h2></div><span className="result-count">PICKED FROM {count} NEARBY {count === 1 ? 'SPOT' : 'SPOTS'}</span></div>
          <div className="place-card">
            <div><span className="place-type">{place.primaryTypeDisplayName?.text || 'RESTAURANT'}</span><h3>{place.displayName.text}</h3>{place.formattedAddress && <p><Icon name="pin" size={16} /> {place.formattedAddress}</p>}{place.rating != null && <p className="rating"><span>★</span> {place.rating} {place.userRatingCount != null && <small>({place.userRatingCount.toLocaleString()} ratings)</small>}</p>}
              {(place.dineIn || place.takeout || place.delivery) && <p className="service-options">{[place.dineIn && 'Dine-in', place.takeout && 'Takeout', place.delivery && 'Delivery'].filter(Boolean).join(' · ')}</p>}
              <div className="attribution" translate="no">Google Maps</div>
              {place.attributions?.map((attribution, index) => attribution.provider && <div className="provider" key={`${attribution.provider}-${index}`}>{attribution.providerUri ? <a href={attribution.providerUri} target="_blank" rel="noreferrer">{attribution.provider}</a> : attribution.provider}</div>)}
            </div>
            <a className="maps-link" href={place.googleMapsUri} target="_blank" rel="noreferrer">View on Google Maps <Icon name="arrow" size={18} /></a>
          </div>
        </section>}

        <section className="how" id="how-it-works">
          <div className="how-intro"><span>THE NOT-SO-SECRET RECIPE</span><h2>Less deciding.<br /><em>More dining.</em></h2></div>
          <div className="step"><span>01</span><h3>Set your range</h3><p>Tell us how far you’re happy to wander.</p></div>
          <div className="step"><span>02</span><h3>Leave it to us</h3><p>We’ll randomly pick a nearby restaurant that Google says is open now and has a recent review.</p></div>
          <div className="step"><span>03</span><h3>Go enjoy</h3><p>Follow your appetite and dig in.</p></div>
        </section>
      </main>
      <footer><span className="footer-brand">uptoyou<span>.</span></span><span>GOOD FOOD IS CLOSER THAN YOU THINK.</span><span>MADE FOR THE MOMENT <span className="heart">♥</span></span></footer>
    </div>
  )
}

export default App
