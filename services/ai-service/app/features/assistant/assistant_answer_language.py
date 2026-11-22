"""Check explanatory prose separately from names and verbatim source quotations."""
import re
from app.features.execution.output_validation import VIETNAMESE_MARKS,looks_vietnamese,reject_output

def normalized(text):return ' '.join(text.split()).casefold()

def explanatory_prose(text,evidence):
    known=normalized(evidence)
    def quote(match):
        quoted=next((part for part in match.groups() if part is not None),'')
        return ' '*len(match.group()) if quoted.strip() and normalized(quoted) in known else match.group()
    residual=re.sub(r'```[^\n]*\n(.*?)```|`([^`\n]+)`|["“]([^"”\n]+)["”]',quote,text,flags=re.S)
    # Explicit source fields can contain titles in either language, including
    # Vietnamese titles with lowercase words. They are not explanatory prose.
    for match in re.finditer(r'(?mi)^\s*(?:[\d.)]+\s*)?(?:English|Vietnamese|Title|Project title|Tên đề tài|Tên dự án|Tên tiếng Anh|Tên tiếng Việt)\s*:\s*([^\n]{3,512})$',evidence):
        value=match.group(1).strip().rstrip('.;')
        pattern=re.escape(value).replace(r'\ ',r'\s+')
        residual=re.sub(pattern,lambda m:' '*len(m.group()),residual,flags=re.I)
    tokens=list(re.finditer(r'[^\W_][\w’\'-]*',residual))
    spans=[];verbs={'is','are','was','were','has','have','had','will','can','does','do','describes','states','provides'}
    for start,token in enumerate(tokens):
        word=token.group()
        if not word[0].isupper():continue
        ends=[];gap=0
        for index in range(start+1,min(start+64,len(tokens))):
            previous=tokens[index-1];current=tokens[index]
            if not re.fullmatch(r'[\s,()&/-]*',residual[previous.end():current.start()]):break
            part=current.group()
            if part[0].isupper():ends.append(current.end());gap=0
            elif part.casefold() not in verbs and not part[0].isdigit() and gap<2:gap+=1
            else:break
        if sum(c.isupper() for c in word)>=2:ends.append(token.end())
        for end in sorted(ends,reverse=True):
            candidate=residual[token.start():end]
            if normalized(candidate) in known:
                spans.append((token.start(),end));break
    chars=list(residual)
    for start,end in spans:chars[start:end]=' '*(end-start)
    residual=''.join(chars)
    # A short source-backed label (Leader: <name>) is a valid factual fragment.
    residual=re.sub(r'\b([^\W\d_][\w-]*)\s*:',lambda m:' '*len(m.group()) if normalized(m[1]) in known else m.group(),residual)
    return residual

def validate_preferred_language(text,language,evidence,failure_code):
    if language not in {'vi','en'}:return text
    prose=explanatory_prose(text,evidence)
    words=re.findall(r'[^\W\d_]+',prose.casefold())
    if not words:return text
    vietnamese=looks_vietnamese(prose)
    short_vi=len(words)<=4 and any(c in VIETNAMESE_MARKS for c in prose.casefold())
    if (language=='vi' and not (vietnamese or short_vi)) or (language=='en' and (vietnamese or short_vi)):
        reject_output(failure_code,'ANSWER_LANGUAGE_PREFERENCE')
    return text
