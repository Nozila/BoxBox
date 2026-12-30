# Puts Tracer around the rules, only in the copy that is built for the replay: which ones had something to say in each request, and how it goes without each one.
import re, sys
for name in ['Landed', 'Truly', 'Wits', 'Sequel', 'Native']:
    p = 'src/%s.cs' % name; s = open(p, encoding='utf-8', newline='').read(); out, at, cls = [], 0, name
    for m in re.finditer(r'(?m)^( *)(?:internal static|static internal) class (\w+)|^( *)((?:internal |public )?static )(string|bool\??) (\w+)\(([^()]*)\)(?=\s*\{)', s):
        if m.group(2): cls = m.group(2); continue
        kind, fn, args = m.group(5), m.group(6), m.group(7); end = s.find('\n        }', m.end()) if s[m.end():m.end() + 3].strip() == '' else s.find('\n', m.end()); body = s[m.end():end]
        if kind == 'string' and 'null' not in body or fn in ('Plainer', 'Wanted', 'Root_', 'Copy', 'Want', 'Stem_') or len(body) < 60: continue
        names = [(('out ' if a.strip().startswith('out ') else 'ref ' if a.strip().startswith('ref ') else '') + re.sub(r'\s*=.*', '', a).split()[-1]) for a in re.split(r',(?![^<]*>)', args) if a.strip()]
        out.append(s[at:m.start()]); out.append('%s%s%s %s(%s) { long from__ = System.Diagnostics.Stopwatch.GetTimestamp(); var got__ = %s__(%s); Tracer.Cost("%s.%s", from__); return Tracer.Go("%s.%s", got__); }\r\n%s%s%s %s__(%s)' % (m.group(3), m.group(4), kind, fn, args, fn, ', '.join(names), cls, fn, cls, fn, m.group(3), m.group(4), kind, fn, args)); at = m.end()
    out.append(s[at:]); open(p, 'w', encoding='utf-8', newline='').write(''.join(out)); print(name, sum(1 for x in out if 'Tracer.Go' in x))
