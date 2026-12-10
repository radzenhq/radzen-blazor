import { chromium } from 'playwright';
import { fileURLToPath } from 'node:url';
import path from 'node:path';

const script = path.join(path.dirname(fileURLToPath(import.meta.url)), '..', 'Radzen.Blazor', 'wwwroot', 'Radzen.Blazor.js');

const browser = await chromium.launch();
const page = await browser.newPage();
const errors = [];
page.on('pageerror', error => errors.push(error.message));
await page.setContent('<!DOCTYPE html><html><body></body></html>');
await page.addScriptTag({ path: script });

const cases = await page.evaluate(() => {
    const render = (id, parent) => {
        const element = document.createElement('div');
        element.id = id;
        parent.appendChild(element);
        return element;
    };
    const anchor = render('anchor', document.body);
    const home = render('home', document.body);
    const results = {};

    const unopenedInBody = render('unopened-in-body', document.body);
    Radzen.destroyPopup('unopened-in-body');
    results['a popup rendered in the body and never opened stays for Blazor to remove'] = unopenedInBody.parentNode === document.body;

    const openedInBody = render('opened-in-body', document.body);
    Radzen.openPopup(anchor, 'opened-in-body');
    Radzen.closePopup('opened-in-body');
    Radzen.destroyPopup('opened-in-body');
    Radzen.destroyPopup('opened-in-body');
    results['a popup rendered in the body and destroyed twice stays for Blazor to remove'] = openedInBody.parentNode === document.body;

    const reopened = render('reopened', home);
    Radzen.openPopup(anchor, 'reopened');
    Radzen.closePopup('reopened');
    Radzen.openPopup(anchor, 'reopened');
    Radzen.destroyPopup('reopened');
    results['a popup opened twice goes back to where it was rendered'] = reopened.parentNode === home;

    const unopened = render('unopened', home);
    Radzen.destroyPopup('unopened');
    results['a popup never opened stays where it was rendered'] = unopened.parentNode === home;

    const removedHome = render('removed-home', document.body);
    const orphan = render('orphan', removedHome);
    Radzen.openPopup(anchor, 'orphan');
    removedHome.remove();
    Radzen.destroyPopup('orphan');
    results['a popup whose home was removed leaves the page'] = !orphan.isConnected;

    return results;
});

await browser.close();

const failed = Object.entries(cases).filter(([, passed]) => !passed).map(([name]) => name);
for (const [name, passed] of Object.entries(cases)) {
    console.log(`${passed ? 'pass' : 'FAIL'}: ${name}`);
}
for (const error of errors) {
    console.log(`page error: ${error}`);
}
process.exit(failed.length === 0 && errors.length === 0 ? 0 : 1);
