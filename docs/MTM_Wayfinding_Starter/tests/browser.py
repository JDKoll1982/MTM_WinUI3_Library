from playwright.sync_api import sync_playwright
from pathlib import Path
import shutil
p=Path(__file__).resolve().parents[1]/'mockups'
with sync_playwright() as w:
    b=w.chromium.launch()
    t=b.new_page(viewport={'width':1360,'height':850},offline=True)
    errors=[]
    t.on('pageerror',lambda e:errors.append(str(e)))
    t.set_default_timeout(2500)
    t.goto((p/'index.html').as_uri())
    def hit(s):t.locator('button').filter(has_text=s).first.click()
    def shot(s):t.screenshot(path=p/(s+'.png'),full_page=True)
    t.fill('input','rack');shot('01-search')
    hit('Rack A-12');shot('02-details');hit('Take me');shot('03-check-in')
    hit('Receiving dock');assert '100 m' in t.inner_text('aside');shot('04-route')
    hit('Map editor');hit('Close south');shot('05-editor');hit('Preview employee')
    t.fill('input','ERP-A12');hit('Rack A-12');hit('Take me');assert '140 m' in t.inner_text('aside')
    hit('Change location');hit('GPS ·');shot('06-satellite')
    hit('Change location');hit('Beacon ·');t.set_viewport_size({'width':450,'height':960});shot('07-beacon')
    assert t.evaluate('document.documentElement.scrollWidth<=innerWidth')
    hit('Clear');t.fill('input','xyz');assert '0 results' in t.inner_text('aside')
    assert not errors,errors
    b.close()
